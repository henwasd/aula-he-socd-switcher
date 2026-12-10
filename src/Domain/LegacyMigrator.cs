using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AulaSocdSwitcher
{
    public static class LegacyMigrator
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static bool MigrateIfNeeded(string baseDir, AppConfig config)
        {
            string profilesDir = Path.Combine(baseDir, "profiles");
            string normalPath = Path.Combine(profilesDir, "normal.json");
            string cs2Path = Path.Combine(profilesDir, "cs2.json");
            string padraoPath = Path.Combine(profilesDir, "padrao.json");

            bool hasLegacyFiles = File.Exists(normalPath) || File.Exists(cs2Path);
            bool alreadyV2 = config.SchemaVersion >= 2 && File.Exists(padraoPath);
            if (alreadyV2) return false;

            if (!hasLegacyFiles && config.SchemaVersion >= 2)
                return false;

            Directory.CreateDirectory(profilesDir);

            // 1. Backup nao-destrutivo dos arquivos v1.x
            if (hasLegacyFiles)
            {
                string backupDir = Path.Combine(profilesDir, "_legacy_backup");
                Directory.CreateDirectory(backupDir);
                if (File.Exists(normalPath))
                {
                    string bNormal = Path.Combine(backupDir, "normal.json");
                    if (!File.Exists(bNormal)) File.Copy(normalPath, bNormal, false);
                }
                if (File.Exists(cs2Path))
                {
                    string bCs2 = Path.Combine(backupDir, "cs2.json");
                    if (!File.Exists(bCs2)) File.Copy(cs2Path, bCs2, false);
                }
            }

            LegacyProfileSnapshot norm = LoadLegacy(normalPath);
            LegacyProfileSnapshot cs2 = LoadLegacy(cs2Path);

            // 2. Converte normal.json -> padrao.json (Preservando cores, brilho por tecla, matriz e SOCD)
            if (norm != null && !File.Exists(padraoPath))
            {
                var padrao = ConvertLegacyToProfile(norm, "padrao", "Padrão", true, config);
                SaveProfileRaw(profilesDir, padrao);
            }

            // 3. Converte cs2.json -> sem-socd.json (perfil extra opcional para consulta/uso)
            string semSocdPath = Path.Combine(profilesDir, "sem-socd.json");
            if (cs2 != null && !File.Exists(semSocdPath))
            {
                var semSocd = ConvertLegacyToProfile(cs2, "sem-socd", "Sem SOCD", false, config);
                SaveProfileRaw(profilesDir, semSocd);
            }

            // 4. Detecta automaticamente as teclas indicadoras de SOCD (ex.: coracao de 19 teclas!)
            if (config.SocdIndicator == null)
                config.SocdIndicator = SocdIndicatorConfig.CreateDefault();

            if (config.SocdIndicator.IndicatorSlots == null || config.SocdIndicator.IndicatorSlots.Count == 0)
            {
                DetectSocdIndicatorFromLegacy(norm, cs2, config.SocdIndicator);
            }

            if (string.IsNullOrEmpty(config.ActiveProfileId) || !File.Exists(Path.Combine(profilesDir, config.ActiveProfileId + ".json")))
                config.ActiveProfileId = "padrao";

            config.SchemaVersion = 2;
            config.Save(Path.Combine(baseDir, "config.json"));
            return true;
        }

        private static LegacyProfileSnapshot LoadLegacy(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                string raw = File.ReadAllText(path);
                if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);
                return Ser.Deserialize<LegacyProfileSnapshot>(raw);
            }
            catch { return null; }
        }

        private static KeyboardProfile ConvertLegacyToProfile(LegacyProfileSnapshot src, string id, string name, bool defaultSocd, AppConfig config)
        {
            var p = new KeyboardProfile
            {
                Id = id,
                Name = name,
                UpdatedAt = src.CapturedAt ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Connection = src.Connection ?? "",
                DefaultSocdEnabled = defaultSocd,
                LedEffectB64 = src.LedEffectB64,
                GameModeB64 = src.GameModeB64,
                KeyMatrixB64 = src.KeyMatrixB64,
                CustomLedB64 = src.CustomLedB64,
                MagneticRtB64 = src.MagneticRtB64
            };

            if (!string.IsNullOrEmpty(src.KeyMatrixB64))
            {
                try
                {
                    byte[] keys = Convert.FromBase64String(src.KeyMatrixB64);
                    p.SocdSlots = AulaProtocol.ScanSocdSlots(keys);
                    if (p.SocdSlots.Count > 0 && (config.AutoDetectedSocdSlots == null || config.AutoDetectedSocdSlots.Count == 0))
                        config.AutoDetectedSocdSlots = new List<SocdSlotEntry>(p.SocdSlots);
                }
                catch { }
            }

            if (src.LedLayers != null)
            {
                p.LedLayers = src.LedLayers.Clone();
            }
            else
            {
                p.LedLayers = InferLedLayersFromCustom(src);
            }

            p.Normalize();
            return p;
        }

        private static LedLayerConfig InferLedLayersFromCustom(LegacyProfileSnapshot snap)
        {
            var cfg = LedLayerConfig.CreateDefaultStatic();
            if (snap == null || string.IsNullOrEmpty(snap.CustomLedB64)) return cfg;
            try
            {
                byte[] cled = Convert.FromBase64String(snap.CustomLedB64);
                if (cled.Length < 512) return cfg;

                var counts = new Dictionary<string, int>();
                foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                {
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", cled[k.Slot * 4 + 1], cled[k.Slot * 4 + 2], cled[k.Slot * 4 + 3]);
                    int cur;
                    counts.TryGetValue(hex, out cur);
                    counts[hex] = cur + 1;
                }

                string bgHex = "#FFFFFF";
                int maxCount = -1;
                foreach (var kv in counts)
                {
                    if (kv.Value > maxCount) { maxCount = kv.Value; bgHex = kv.Key; }
                }

                cfg.Color1 = bgHex;
                foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                {
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", cled[k.Slot * 4 + 1], cled[k.Slot * 4 + 2], cled[k.Slot * 4 + 3]);
                    if (!string.Equals(hex, bgHex, StringComparison.OrdinalIgnoreCase))
                        cfg.PinnedKeys.Add(new PinnedKeyColor { Slot = k.Slot, Hex = hex, Brightness = 100 });
                }
            }
            catch { }
            return cfg;
        }

        private static void DetectSocdIndicatorFromLegacy(LegacyProfileSnapshot norm, LegacyProfileSnapshot cs2, SocdIndicatorConfig ind)
        {
            // Caso 1: Compara normal.json vs cs2.json CustomLedB64 (diferencas = teclas indicadoras do usuario, ex.: coracao 19 teclas)
            if (norm != null && cs2 != null && !string.IsNullOrEmpty(norm.CustomLedB64) && !string.IsNullOrEmpty(cs2.CustomLedB64))
            {
                try
                {
                    byte[] nLed = Convert.FromBase64String(norm.CustomLedB64);
                    byte[] cLed = Convert.FromBase64String(cs2.CustomLedB64);
                    if (nLed.Length >= 512 && cLed.Length >= 512)
                    {
                        var diffSlots = new List<int>();
                        string firstOnHex = null;
                        string firstOffHex = null;

                        foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                        {
                            int off = k.Slot * 4;
                            bool different =
                                Math.Abs(nLed[off + 1] - cLed[off + 1]) > 10 ||
                                Math.Abs(nLed[off + 2] - cLed[off + 2]) > 10 ||
                                Math.Abs(nLed[off + 3] - cLed[off + 3]) > 10;

                            if (different)
                            {
                                // Se a maioria das teclas mudou (usuario mudou o fundo), filtramos abaixo depois;
                                // guardamos primeiro todos que diferem
                                diffSlots.Add(k.Slot);
                                if (firstOnHex == null)
                                    firstOnHex = string.Format("#{0:X2}{1:X2}{2:X2}", nLed[off + 1], nLed[off + 2], nLed[off + 3]);
                                if (firstOffHex == null)
                                    firstOffHex = string.Format("#{0:X2}{1:X2}{2:X2}", cLed[off + 1], cLed[off + 2], cLed[off + 3]);
                            }
                        }

                        if (diffSlots.Count > 0 && diffSlots.Count <= 30)
                        {
                            ind.IndicatorSlots = diffSlots;
                            if (!string.IsNullOrEmpty(firstOnHex)) ind.ColorWhenOn = firstOnHex;
                            if (!string.IsNullOrEmpty(firstOffHex)) ind.ColorWhenOff = firstOffHex;
                            ind.BrightnessWhenOn = 100;
                            ind.BrightnessWhenOff = 100;
                            ind.Enabled = true;
                            return;
                        }
                    }
                }
                catch { }
            }

            // Caso 2: Usuario editou brightness por tecla no normal.json (ex.: 19 teclas em 100% no meio de 42 teclas em 20%)
            if (norm != null && norm.LedLayers != null && norm.LedLayers.PinnedKeys != null && norm.LedLayers.PinnedKeys.Count > 0)
            {
                var brightSlots = new List<int>();
                string firstBrightHex = null;
                foreach (var pk in norm.LedLayers.PinnedKeys)
                {
                    if (pk.GetBrightness() >= 80)
                    {
                        brightSlots.Add(pk.Slot);
                        if (firstBrightHex == null) firstBrightHex = pk.Hex;
                    }
                }
                if (brightSlots.Count > 0 && brightSlots.Count <= 30)
                {
                    ind.IndicatorSlots = brightSlots;
                    if (!string.IsNullOrEmpty(firstBrightHex)) ind.ColorWhenOn = firstBrightHex;
                    // Tenta pegar a cor OFF equivalente do cs2 se existir
                    if (cs2 != null && !string.IsNullOrEmpty(cs2.CustomLedB64))
                    {
                        try
                        {
                            byte[] cLed = Convert.FromBase64String(cs2.CustomLedB64);
                            int s0 = brightSlots[0];
                            ind.ColorWhenOff = string.Format("#{0:X2}{1:X2}{2:X2}", cLed[s0 * 4 + 1], cLed[s0 * 4 + 2], cLed[s0 * 4 + 3]);
                        }
                        catch { }
                    }
                    ind.BrightnessWhenOn = 100;
                    ind.BrightnessWhenOff = 100;
                    ind.Enabled = true;
                    return;
                }
            }

            // Caso 3: cs2.json ainda tem PinnedKeys do coracao
            if (cs2 != null && cs2.LedLayers != null && cs2.LedLayers.PinnedKeys != null &&
                cs2.LedLayers.PinnedKeys.Count > 0 && cs2.LedLayers.PinnedKeys.Count <= 30)
            {
                var slots = new List<int>();
                foreach (var pk in cs2.LedLayers.PinnedKeys) slots.Add(pk.Slot);
                ind.IndicatorSlots = slots;
                ind.ColorWhenOn = "#FF0000";
                ind.ColorWhenOff = cs2.LedLayers.PinnedKeys[0].Hex ?? "#0064FF";
                ind.BrightnessWhenOn = 100;
                ind.BrightnessWhenOff = 100;
                ind.Enabled = true;
            }
        }

        private static void SaveProfileRaw(string profilesDir, KeyboardProfile profile)
        {
            profile.Normalize();
            string path = Path.Combine(profilesDir, profile.Id + ".json");
            File.WriteAllText(path, JsonFormatter.Format(Ser.Serialize(profile)), new UTF8Encoding(false));
        }
    }
}
