using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace AulaSocdSwitcher
{
    public class ProfileService
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        private readonly string _baseDir;
        private readonly string _profilesDir;
        private readonly AppConfig _config;
        private readonly DeviceCommandQueue _queue;

        private string _lastAppliedKeyB64;
        private string _lastAppliedFnB64;
        private string _lastAppliedLedEffB64;
        private string _lastAppliedCustLedB64;
        private string _lastAppliedGameB64;
        private string _lastAppliedRtB64;

        public ProfileService(string baseDir, AppConfig config, DeviceCommandQueue queue)
        {
            _baseDir = baseDir;
            _profilesDir = Path.Combine(baseDir, "profiles");
            _config = config;
            _queue = queue;
            Directory.CreateDirectory(_profilesDir);
        }

        public string ProfilesDir { get { return _profilesDir; } }

        public List<KeyboardProfile> ListProfiles()
        {
            var result = new List<KeyboardProfile>();
            if (!Directory.Exists(_profilesDir)) return result;

            foreach (string file in Directory.GetFiles(_profilesDir, "*.json"))
            {
                try
                {
                    string raw = File.ReadAllText(file);
                    if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);
                    var p = Ser.Deserialize<KeyboardProfile>(raw);
                    // Filtra snapshots legados normal.json/cs2.json que nao possuem "Id"
                    if (p != null && !string.IsNullOrEmpty(p.Id))
                    {
                        p.Normalize();
                        result.Add(p);
                    }
                }
                catch { }
            }

            result.Sort(delegate(KeyboardProfile a, KeyboardProfile b)
            {
                if (string.Equals(a.Id, "padrao", StringComparison.OrdinalIgnoreCase)) return -1;
                if (string.Equals(b.Id, "padrao", StringComparison.OrdinalIgnoreCase)) return 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public KeyboardProfile LoadProfile(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string path = Path.Combine(_profilesDir, id + ".json");
            if (!File.Exists(path)) return null;
            try
            {
                string raw = File.ReadAllText(path);
                if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);
                var p = Ser.Deserialize<KeyboardProfile>(raw);
                if (p != null && !string.IsNullOrEmpty(p.Id))
                {
                    p.Normalize();
                    return p;
                }
            }
            catch { }
            return null;
        }

        public KeyboardProfile GetActiveOrFirstProfile()
        {
            var active = LoadProfile(_config.ActiveProfileId);
            if (active != null) return active;

            var all = ListProfiles();
            if (all.Count > 0)
            {
                _config.ActiveProfileId = all[0].Id;
                return all[0];
            }

            var created = CreateDefaultEmptyProfile("Padrão");
            SaveProfile(created);
            _config.ActiveProfileId = created.Id;
            return created;
        }

        public void SaveProfile(KeyboardProfile profile)
        {
            if (profile == null) return;
            profile.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            profile.Normalize();
            BakeLayersCache(profile);
            Directory.CreateDirectory(_profilesDir);
            string path = Path.Combine(_profilesDir, profile.Id + ".json");
            File.WriteAllText(path, JsonFormatter.Format(Ser.Serialize(profile)), new UTF8Encoding(false));
        }

        public static void BakeLayersCache(KeyboardProfile profile)
        {
            if (profile == null) return;
            profile.Normalize();

            byte[] eff;
            byte[] custom;
            BuildEffectiveLedBlocks(profile, null, null, out eff, out custom);
            profile.LedEffectB64 = Convert.ToBase64String(eff);
            if (custom != null) profile.CustomLedB64 = Convert.ToBase64String(custom);
        }

        public KeyboardProfile CreateProfile(string name, KeyboardProfile template)
        {
            string cleanName = string.IsNullOrWhiteSpace(name) ? "Novo Perfil" : name.Trim();
            string slug = MakeUniqueSlug(cleanName);
            KeyboardProfile p;
            if (template != null)
            {
                p = new KeyboardProfile
                {
                    Id = slug,
                    Name = cleanName,
                    DefaultSocdEnabled = template.DefaultSocdEnabled,
                    LedEffectB64 = template.LedEffectB64,
                    GameModeB64 = template.GameModeB64,
                    KeyMatrixB64 = template.KeyMatrixB64,
                    CustomLedB64 = template.CustomLedB64,
                    FnMatrixB64 = template.FnMatrixB64,
                    MagneticRtB64 = template.MagneticRtB64,
                    LedLayers = template.LedLayers != null ? template.LedLayers.Clone() : LedLayerConfig.CreateDefaultStatic(),
                    SocdSlots = CloneSocdSlots(template.SocdSlots)
                };
            }
            else
            {
                p = CreateDefaultEmptyProfile(cleanName);
                p.Id = slug;
            }
            SaveProfile(p);
            return p;
        }

        public KeyboardProfile DuplicateProfile(string sourceId, string newName)
        {
            var src = LoadProfile(sourceId);
            return CreateProfile(newName, src);
        }

        public KeyboardProfile RenameProfile(string id, string newName)
        {
            var p = LoadProfile(id);
            if (p == null) return null;
            p.Name = string.IsNullOrWhiteSpace(newName) ? p.Name : newName.Trim();
            SaveProfile(p);
            return p;
        }

        public bool DeleteProfile(string id)
        {
            var all = ListProfiles();
            if (all.Count <= 1) return false;
            string path = Path.Combine(_profilesDir, id + ".json");
            if (!File.Exists(path)) return false;
            File.Delete(path);
            if (string.Equals(_config.ActiveProfileId, id, StringComparison.OrdinalIgnoreCase))
            {
                var remaining = ListProfiles();
                if (remaining.Count > 0)
                    _config.ActiveProfileId = remaining[0].Id;
            }
            return true;
        }

        public KeyboardProfile CaptureFromKeyboard(string id, string name, bool includeRt)
        {
            var blocks = _queue.Run(dev => AulaProtocol.ReadFullProfileBlocks(dev, _config.ChunkDelayMs, includeRt));
            var socdSlots = AulaProtocol.ScanSocdSlots(blocks.KeyMatrix512);
            if (socdSlots.Count > 0)
            {
                _config.AutoDetectedSocdSlots = socdSlots;
                _config.Save(Path.Combine(_baseDir, "config.json"));
            }

            var p = new KeyboardProfile
            {
                Id = string.IsNullOrEmpty(id) ? MakeUniqueSlug(name) : id,
                Name = string.IsNullOrWhiteSpace(name) ? "Perfil Capturado" : name.Trim(),
                UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Connection = blocks.Connection,
                DefaultSocdEnabled = socdSlots.Count > 0,
                LedEffectB64 = Convert.ToBase64String(blocks.LedEffect16),
                GameModeB64 = Convert.ToBase64String(blocks.GameMode56),
                KeyMatrixB64 = Convert.ToBase64String(blocks.KeyMatrix512),
                CustomLedB64 = Convert.ToBase64String(blocks.CustomLed512),
                FnMatrixB64 = blocks.FnMatrix512 != null ? Convert.ToBase64String(blocks.FnMatrix512) : null,
                MagneticRtB64 = blocks.MagneticRt1024 != null ? Convert.ToBase64String(blocks.MagneticRt1024) : null,
                SocdSlots = socdSlots,
                LedLayers = InferLedLayersFromBlocks(blocks.LedEffect16, blocks.CustomLed512)
            };
            SaveProfile(p);
            return p;
        }

        public byte[] BuildEffectiveKeyMatrix(KeyboardProfile profile, bool enableSocd)
        {
            byte[] keys = (profile != null && !string.IsNullOrEmpty(profile.KeyMatrixB64))
                ? Convert.FromBase64String(profile.KeyMatrixB64)
                : new byte[512];

            var slots = (profile != null && profile.SocdSlots != null && profile.SocdSlots.Count > 0)
                ? profile.SocdSlots
                : _config.AutoDetectedSocdSlots;

            if (slots == null || slots.Count == 0)
                slots = AulaProtocol.ScanSocdSlots(keys);

            if (!enableSocd)
            {
                // Anti-VAC: garante remocao de QUALQUER entrada SOCD (0x0B) existente na matriz
                for (int i = 0; i < 128; i++)
                {
                    int off = i * 4;
                    if (keys[off] == 0x0B)
                    {
                        keys[off] = 0;
                        keys[off + 1] = 0;
                        keys[off + 2] = 0;
                        keys[off + 3] = 0;
                    }
                }
                if (slots != null && (profile == null || string.IsNullOrEmpty(profile.KeyMatrixB64)))
                {
                    foreach (var s in slots)
                    {
                        if (s.Slot < 0 || s.Slot >= 128) continue;
                        int off = s.Slot * 4;
                        keys[off] = 0;
                        keys[off + 1] = 0;
                        keys[off + 2] = 0;
                        keys[off + 3] = 0;
                    }
                }
                return keys;
            }

            if (slots != null)
            {
                foreach (var s in slots)
                {
                    if (s.Slot < 0 || s.Slot >= 128) continue;
                    int off = s.Slot * 4;
                    keys[off] = 0x0B;
                    keys[off + 1] = (byte)s.Mode;
                    keys[off + 2] = (byte)s.Key1;
                    keys[off + 3] = (byte)s.Key2;
                }
            }
            return keys;
        }

        public static void BuildEffectiveLedBlocks(
            KeyboardProfile profile,
            SocdIndicatorConfig indicator,
            bool? socdState,
            out byte[] ledEffect16,
            out byte[] customLed512)
        {
            profile.Normalize();
            var layers = profile.LedLayers;

            ledEffect16 = new byte[16];
            if (!string.IsNullOrEmpty(profile.LedEffectB64))
            {
                try
                {
                    byte[] prev = Convert.FromBase64String(profile.LedEffectB64);
                    if (prev.Length >= 16) Array.Copy(prev, ledEffect16, 16);
                }
                catch { }
            }
            else
            {
                ledEffect16[8] = 1;
            }

            if (layers.IsNativeFirmwareMode())
            {
                Color c1 = LedEffectsRenderer.ParseHex(layers.Color1, Color.FromArgb(0, 140, 255));
                ledEffect16[0] = (byte)Math.Max(1, Math.Min(19, layers.NativeMode));
                ledEffect16[1] = c1.R;
                ledEffect16[2] = c1.G;
                ledEffect16[3] = c1.B;
                ledEffect16[4] = 0xFF;
                ledEffect16[8] = (byte)(layers.NativeRandomColor ? 1 : 0);
                ledEffect16[9] = (byte)Math.Max(0, Math.Min(5, layers.NativeBrightness));
                ledEffect16[10] = (byte)Math.Max(0, Math.Min(5, layers.NativeSpeed));
                ledEffect16[11] = (byte)(layers.NativeDirection == 1 ? 1 : 0);
                ledEffect16[14] = 0xAA;
                ledEffect16[15] = 0x55;
                customLed512 = null;
            }
            else
            {
                customLed512 = new byte[512];
                LedEffectsRenderer.RenderFrame(layers, 0.0, customLed512, applyGlobalBrightness: false, indicator: indicator, socdState: socdState);

                Color c1 = LedEffectsRenderer.ParseHex(layers.Color1, Color.White);
                ledEffect16[0] = 20; // Custom per-key
                ledEffect16[1] = c1.R;
                ledEffect16[2] = c1.G;
                ledEffect16[3] = c1.B;
                ledEffect16[4] = 0xFF;
                ledEffect16[9] = 5; // Teto global sempre 100% -> 1 unico controle real de brilho!
                ledEffect16[14] = 0xAA;
                ledEffect16[15] = 0x55;
            }
        }

        public byte[] ReadLiveGameMode()
        {
            return _queue.Run(dev => AulaProtocol.ReadGameMode(dev, _config.ChunkDelayMs));
        }

        public byte[] ReadLiveMagneticRt()
        {
            return _queue.Run(dev => AulaProtocol.ReadMagneticRt(dev, _config.ChunkDelayMs));
        }

        public byte[] ReadLiveKeyMatrix()
        {
            return _queue.Run(dev => AulaProtocol.ReadKeyMatrix(dev, _config.ChunkDelayMs));
        }

        public byte[] ReadLiveFnMatrix()
        {
            return _queue.Run(dev => AulaProtocol.ReadFnMatrix(dev, _config.ChunkDelayMs));
        }

        public void ReadLiveKeyAndFnMatrices(out byte[] key512, out byte[] fn512)
        {
            byte[] k = null;
            byte[] f = null;
            _queue.Run(dev =>
            {
                k = AulaProtocol.ReadKeyMatrix(dev, _config.ChunkDelayMs);
                Thread.Sleep(240);
                f = AulaProtocol.ReadFnMatrix(dev, _config.ChunkDelayMs);
                return 0;
            });
            key512 = k;
            fn512 = f;
        }

        public ApplyResult ApplyEffectiveState(
            KeyboardProfile profile,
            bool socdOn,
            bool forceLedWrite = false,
            bool forceKeyWrite = false,
            bool forceGameModeWrite = false,
            bool forceRtWrite = false,
            bool forceFnWrite = false)
        {
            if (profile == null) profile = GetActiveOrFirstProfile();
            profile.Normalize();

            byte[] effKeyMatrix = BuildEffectiveKeyMatrix(profile, socdOn);
            string effKeyB64 = Convert.ToBase64String(effKeyMatrix);

            byte[] effLed16;
            byte[] effCustLed512;
            BuildEffectiveLedBlocks(profile, _config.SocdIndicator, socdOn, out effLed16, out effCustLed512);
            string effLedB64 = Convert.ToBase64String(effLed16);
            string effCustB64 = effCustLed512 != null ? Convert.ToBase64String(effCustLed512) : "";

            string effFnB64 = profile.FnMatrixB64 ?? "";
            string effGameB64 = profile.GameModeB64 ?? "";
            string effRtB64 = profile.MagneticRtB64 ?? "";
            bool hasKeyBlock = !string.IsNullOrEmpty(profile.KeyMatrixB64) || (_config.AutoDetectedSocdSlots != null && _config.AutoDetectedSocdSlots.Count > 0);

            bool needKey = hasKeyBlock && (forceKeyWrite || effKeyB64 != _lastAppliedKeyB64);
            bool needFn = !string.IsNullOrEmpty(effFnB64) && (forceFnWrite || (!string.IsNullOrEmpty(_lastAppliedFnB64) && effFnB64 != _lastAppliedFnB64));
            bool needGame = !string.IsNullOrEmpty(effGameB64) && (forceGameModeWrite || (!string.IsNullOrEmpty(_lastAppliedGameB64) && effGameB64 != _lastAppliedGameB64));
            bool needRt = !string.IsNullOrEmpty(effRtB64) && (forceRtWrite || (!string.IsNullOrEmpty(_lastAppliedRtB64) && effRtB64 != _lastAppliedRtB64));

            var blocks = new List<string>();
            string connection = _queue.Run(dev =>
            {
                bool isUsbWired = dev.OutputReportLength >= 65;

                if (needKey)
                {
                    AulaProtocol.WriteKeyMatrix(dev, effKeyMatrix, _config.ChunkDelayMs);
                    _lastAppliedKeyB64 = effKeyB64;
                    blocks.Add("KEY_MATRIX");
                }

                if (needFn)
                {
                    byte[] fnBytes = Convert.FromBase64String(effFnB64);
                    AulaProtocol.WriteFnMatrix(dev, fnBytes, _config.ChunkDelayMs);
                    _lastAppliedFnB64 = effFnB64;
                    blocks.Add("FN_MATRIX");
                }
                else if (string.IsNullOrEmpty(_lastAppliedFnB64) && !string.IsNullOrEmpty(effFnB64))
                {
                    _lastAppliedFnB64 = effFnB64;
                }

                bool wantUsbLive = isUsbWired && profile.LedLayers.IsUsbLiveAnimated();
                if (wantUsbLive)
                {
                    blocks.Add("USB_LIVE_FX");
                }
                else
                {
                    if (isUsbWired) HidTransport.ClearLiveRgbStream(dev);

                    bool ledChanged = forceLedWrite
                        || (effLedB64 != _lastAppliedLedEffB64)
                        || (effCustB64 != _lastAppliedCustLedB64);

                    if (ledChanged)
                    {
                        AulaProtocol.WriteLedConfig(dev, effLed16, effCustLed512, _config.ChunkDelayMs);
                        _lastAppliedLedEffB64 = effLedB64;
                        _lastAppliedCustLedB64 = effCustB64;
                        blocks.Add(effCustLed512 != null ? "CUSTOM_LED" : "NATIVE_LED(" + effLed16[0] + ")");
                    }
                }

                if (needGame)
                {
                    byte[] gameBytes = Convert.FromBase64String(effGameB64);
                    AulaProtocol.WriteGameMode(dev, gameBytes, _config.ChunkDelayMs);
                    _lastAppliedGameB64 = effGameB64;
                    blocks.Add("GAME_MODE");
                }
                else if (string.IsNullOrEmpty(_lastAppliedGameB64) && !string.IsNullOrEmpty(effGameB64))
                {
                    _lastAppliedGameB64 = effGameB64;
                }

                if (needRt)
                {
                    byte[] rtBytes = Convert.FromBase64String(effRtB64);
                    AulaProtocol.WriteMagneticRt(dev, rtBytes, _config.ChunkDelayMs);
                    _lastAppliedRtB64 = effRtB64;
                    blocks.Add("MAGNETIC_RT");
                }
                else if (string.IsNullOrEmpty(_lastAppliedRtB64) && !string.IsNullOrEmpty(effRtB64))
                {
                    _lastAppliedRtB64 = effRtB64;
                }

                return dev.MatchedLabel;
            });

            // Sincroniza streamer USB fora da fila HID (sempre respeitando dongle = standby silencioso)
            if (_queue.Streamer != null)
            {
                if (profile.LedLayers.IsUsbLiveAnimated())
                    _queue.Streamer.SetActiveState(_config, profile.LedLayers, _config.SocdIndicator, socdOn);
                else
                    _queue.Streamer.SetActiveState(_config, null, null, null);
            }

            return new ApplyResult
            {
                Connection = connection,
                SocdEnabled = socdOn,
                ProfileName = profile.Name,
                AppliedBlocks = blocks.Count > 0 ? string.Join(", ", blocks) : "NO_CHANGE"
            };
        }

        private static KeyboardProfile CreateDefaultEmptyProfile(string name)
        {
            var p = new KeyboardProfile
            {
                Id = "padrao",
                Name = name,
                UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                DefaultSocdEnabled = true,
                LedLayers = LedLayerConfig.CreateDefaultStatic(),
                SocdSlots = new List<SocdSlotEntry>()
            };
            p.Normalize();
            return p;
        }

        private static List<SocdSlotEntry> CloneSocdSlots(List<SocdSlotEntry> src)
        {
            var list = new List<SocdSlotEntry>();
            if (src != null)
            {
                foreach (var s in src) list.Add(s.Clone());
            }
            return list;
        }

        private static LedLayerConfig InferLedLayersFromBlocks(byte[] ledEff16, byte[] customLed512)
        {
            var cfg = LedLayerConfig.CreateDefaultStatic();
            if (ledEff16 != null && ledEff16.Length >= 16)
            {
                int mode = ledEff16[0];
                if (mode >= 1 && mode <= 19)
                {
                    cfg.ModeType = LedLayerConfig.MODE_NATIVE;
                    cfg.NativeMode = mode;
                    cfg.Color1 = LedEffectsRenderer.ToHex(Color.FromArgb(ledEff16[1], ledEff16[2], ledEff16[3]));
                    cfg.NativeRandomColor = ledEff16[8] != 0;
                    cfg.NativeBrightness = Math.Max(0, Math.Min(5, (int)ledEff16[9]));
                    cfg.NativeSpeed = Math.Max(0, Math.Min(5, (int)ledEff16[10]));
                    cfg.NativeDirection = ledEff16[11] == 1 ? 1 : 0;
                    return cfg;
                }
            }

            if (customLed512 != null && customLed512.Length >= 512)
            {
                var counts = new Dictionary<string, int>();
                foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                {
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", customLed512[k.Slot * 4 + 1], customLed512[k.Slot * 4 + 2], customLed512[k.Slot * 4 + 3]);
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
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", customLed512[k.Slot * 4 + 1], customLed512[k.Slot * 4 + 2], customLed512[k.Slot * 4 + 3]);
                    if (!string.Equals(hex, bgHex, StringComparison.OrdinalIgnoreCase))
                        cfg.PinnedKeys.Add(new PinnedKeyColor { Slot = k.Slot, Hex = hex, Brightness = 100 });
                }
            }
            return cfg;
        }

        private string MakeUniqueSlug(string name)
        {
            string baseSlug = Slugify(name);
            string candidate = baseSlug;
            int n = 2;
            while (File.Exists(Path.Combine(_profilesDir, candidate + ".json"))
                || string.Equals(candidate, "normal", StringComparison.OrdinalIgnoreCase)
                || string.Equals(candidate, "cs2", StringComparison.OrdinalIgnoreCase))
            {
                candidate = baseSlug + "-" + n;
                n++;
            }
            return candidate;
        }

        public static string Slugify(string name)
        {
            string s = (name ?? "").Trim().ToLowerInvariant();
            s = s.Replace("ã", "a").Replace("á", "a").Replace("à", "a").Replace("â", "a")
                 .Replace("é", "e").Replace("ê", "e").Replace("í", "i")
                 .Replace("ó", "o").Replace("ô", "o").Replace("õ", "o")
                 .Replace("ú", "u").Replace("ç", "c");
            s = Regex.Replace(s, @"[^a-z0-9]+", "-").Trim('-');
            return string.IsNullOrEmpty(s) ? "perfil" : s;
        }
    }
}
