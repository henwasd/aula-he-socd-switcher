using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace AulaSocdSwitcher
{
    public class ProfileSummary
    {
        public bool SocdEnabled { get; set; }
        public int LedMode { get; set; }
        public string Rgb { get; set; }
        public int Brightness { get; set; }
        public int ColorMode { get; set; }
    }

    public class ProfileSnapshot
    {
        public string CapturedAt { get; set; }
        public string Connection { get; set; }
        public ProfileSummary Summary { get; set; }
        public string LedEffectB64 { get; set; }
        public string GameModeB64 { get; set; }
        public string KeyMatrixB64 { get; set; }
        public string CustomLedB64 { get; set; }
        public string MagneticRtB64 { get; set; }
    }

    public class ApplyResult
    {
        public string Connection { get; set; }
        public bool SocdEnabled { get; set; }
        public string AppliedBlocks { get; set; }
    }

    public static class ProfileManager
    {
        private static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static string GetProfilePath(string baseDir, string name)
        {
            return Path.Combine(Path.Combine(baseDir, "profiles"), name + ".json");
        }

        public static bool HasFullProfilePair(string baseDir)
        {
            return File.Exists(GetProfilePath(baseDir, "normal")) && File.Exists(GetProfilePath(baseDir, "cs2"));
        }

        public static List<SocdSlotEntry> ScanSocdSlots(byte[] keyMatrix)
        {
            var found = new List<SocdSlotEntry>();
            for (int i = 0; i < 128; i++)
            {
                int off = i * 4;
                if (keyMatrix[off] == 0x0B)
                {
                    found.Add(new SocdSlotEntry
                    {
                        Slot = i,
                        Mode = keyMatrix[off + 1],
                        Key1 = keyMatrix[off + 2],
                        Key2 = keyMatrix[off + 3]
                    });
                }
            }
            return found;
        }

        public static ProfileSnapshot CaptureProfile(AppConfig cfg, string baseDir, string name, bool includeCustomLed = true, bool includeRt = false)
        {
            var dev = HidProtocol.FindPrimaryDevice(cfg);
            int delay = cfg.ChunkDelayMs;

            byte[] ledBytes = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_LED_EFFECT, 16, null, 1200, 1, delay);
            Thread.Sleep(220);
            byte[] gameBytes = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_GAME_MODE, 56, null, 1200, 1, delay);
            Thread.Sleep(220);
            byte[] keyBytes = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_KEY, 512, null, 1200, 1, delay);

            string customLedB64 = null;
            if (includeCustomLed)
            {
                Thread.Sleep(300);
                byte[] customLed = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_CUSTOM_LED, 512, null, 1200, 1, delay);
                customLedB64 = Convert.ToBase64String(customLed);
            }

            string rtB64 = null;
            if (includeRt)
            {
                Thread.Sleep(300);
                byte[] rtBytes = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_MAGNETIC_RT, 1024, null, 1500, 1, delay);
                rtB64 = Convert.ToBase64String(rtBytes);
            }

            var socdSlots = ScanSocdSlots(keyBytes);
            if (socdSlots.Count > 0)
            {
                cfg.AutoDetectedSocdSlots = socdSlots;
                cfg.Save(Path.Combine(baseDir, "config.json"));
            }

            var snap = new ProfileSnapshot
            {
                CapturedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Connection = dev.MatchedLabel,
                Summary = new ProfileSummary
                {
                    SocdEnabled = socdSlots.Count > 0,
                    LedMode = ledBytes[0],
                    Rgb = string.Format("#{0:X2}{1:X2}{2:X2}", ledBytes[1], ledBytes[2], ledBytes[3]),
                    Brightness = ledBytes[9],
                    ColorMode = ledBytes[8]
                },
                LedEffectB64 = Convert.ToBase64String(ledBytes),
                GameModeB64 = Convert.ToBase64String(gameBytes),
                KeyMatrixB64 = Convert.ToBase64String(keyBytes),
                CustomLedB64 = customLedB64,
                MagneticRtB64 = rtB64
            };

            string outPath = GetProfilePath(baseDir, name);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, JsonFormatter.Format(Ser.Serialize(snap)), new UTF8Encoding(false));
            return snap;
        }

        public static ApplyResult ApplyMode(AppConfig cfg, string baseDir, bool enableSocd)
        {
            string normalPath = GetProfilePath(baseDir, "normal");
            string cs2Path = GetProfilePath(baseDir, "cs2");

            if (File.Exists(normalPath) && File.Exists(cs2Path))
            {
                string targetPath = enableSocd ? normalPath : cs2Path;
                string comparePath = enableSocd ? cs2Path : normalPath;
                return ApplySnapshot(cfg, targetPath, comparePath);
            }

            return ApplySocdOnlyFallback(cfg, baseDir, enableSocd);
        }

        private static ApplyResult ApplySnapshot(AppConfig cfg, string targetPath, string comparePath)
        {
            var target = Ser.Deserialize<ProfileSnapshot>(File.ReadAllText(targetPath));
            var other = File.Exists(comparePath) ? Ser.Deserialize<ProfileSnapshot>(File.ReadAllText(comparePath)) : null;

            var dev = HidProtocol.FindPrimaryDevice(cfg);
            int delay = cfg.ChunkDelayMs;
            var blocks = new List<string>();

            bool ledChanged = !string.IsNullOrEmpty(target.LedEffectB64) && (other == null || target.LedEffectB64 != other.LedEffectB64);
            if (ledChanged)
            {
                byte[] led = Convert.FromBase64String(target.LedEffectB64);
                led[4] = 0xFF;
                led[14] = 0xAA;
                led[15] = 0x55;
                HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_LED_EFFECT, 16, led, 1200, 1, delay);
                blocks.Add("LED_EFFECT");
                Thread.Sleep(180);
            }

            bool keyChanged = !string.IsNullOrEmpty(target.KeyMatrixB64) && (other == null || target.KeyMatrixB64 != other.KeyMatrixB64);
            if (keyChanged)
            {
                byte[] keys = Convert.FromBase64String(target.KeyMatrixB64);
                HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_KEY, 512, keys, 1200, 1, delay);
                blocks.Add("KEY_MATRIX");
                Thread.Sleep(240);
            }

            bool customLedChanged = !string.IsNullOrEmpty(target.CustomLedB64) && other != null && !string.IsNullOrEmpty(other.CustomLedB64) && target.CustomLedB64 != other.CustomLedB64;
            if (customLedChanged)
            {
                byte[] cled = Convert.FromBase64String(target.CustomLedB64);
                HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_CUSTOM_LED, 512, cled, 1200, 1, delay);
                blocks.Add("CUSTOM_LED");
                if (!string.IsNullOrEmpty(target.LedEffectB64))
                {
                    Thread.Sleep(120);
                    byte[] led = Convert.FromBase64String(target.LedEffectB64);
                    led[4] = 0xFF;
                    led[14] = 0xAA;
                    led[15] = 0x55;
                    HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_LED_EFFECT, 16, led, 1200, 1, delay);
                }
                Thread.Sleep(240);
            }

            bool gameChanged = !string.IsNullOrEmpty(target.GameModeB64) && other != null && !string.IsNullOrEmpty(other.GameModeB64) && target.GameModeB64 != other.GameModeB64;
            if (gameChanged)
            {
                byte[] gm = Convert.FromBase64String(target.GameModeB64);
                HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_GAME_MODE, 56, gm, 1200, 1, delay);
                blocks.Add("GAME_MODE");
                Thread.Sleep(220);
            }

            bool rtChanged = !string.IsNullOrEmpty(target.MagneticRtB64) && other != null && !string.IsNullOrEmpty(other.MagneticRtB64) && target.MagneticRtB64 != other.MagneticRtB64;
            if (rtChanged)
            {
                byte[] rt = Convert.FromBase64String(target.MagneticRtB64);
                HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_MAGNETIC_RT, 1024, rt, 1500, 1, delay);
                blocks.Add("MAGNETIC_RT");
            }

            return new ApplyResult
            {
                Connection = dev.MatchedLabel,
                SocdEnabled = target.Summary != null && target.Summary.SocdEnabled,
                AppliedBlocks = blocks.Count > 0 ? string.Join(", ", blocks) : "NO_DIFF"
            };
        }

        private static ApplyResult ApplySocdOnlyFallback(AppConfig cfg, string baseDir, bool enableSocd)
        {
            var dev = HidProtocol.FindPrimaryDevice(cfg);
            int delay = cfg.ChunkDelayMs;
            string backupPath = Path.Combine(baseDir, "keymatrix-backup.bin");

            byte[] keys;
            if (File.Exists(backupPath))
            {
                keys = File.ReadAllBytes(backupPath);
                if (keys.Length != 512)
                {
                    keys = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_KEY, 512, null, 1200, 1, delay);
                    File.WriteAllBytes(backupPath, keys);
                    Thread.Sleep(350);
                }
            }
            else
            {
                keys = HidProtocol.TransferBlock(dev, HidProtocol.CMD_GET_KEY, 512, null, 1200, 1, delay);
                File.WriteAllBytes(backupPath, keys);
                Thread.Sleep(350);
            }

            var slots = ScanSocdSlots(keys);
            if (slots.Count > 0)
            {
                cfg.AutoDetectedSocdSlots = slots;
                cfg.Save(Path.Combine(baseDir, "config.json"));
            }
            else if (cfg.AutoDetectedSocdSlots != null && cfg.AutoDetectedSocdSlots.Count > 0)
            {
                slots = cfg.AutoDetectedSocdSlots;
            }
            else
            {
                throw new Exception("Nenhuma tecla com SOCD detectada no teclado. Ligue o SOCD no AULA HUB primeiro ou salve os perfis Normal/CS2 pelo menu da bandeja.");
            }

            byte[] outKeys = (byte[])keys.Clone();
            foreach (var s in slots)
            {
                int off = s.Slot * 4;
                if (enableSocd)
                {
                    outKeys[off] = 0x0B;
                    outKeys[off + 1] = (byte)s.Mode;
                    outKeys[off + 2] = (byte)s.Key1;
                    outKeys[off + 3] = (byte)s.Key2;
                }
                else
                {
                    outKeys[off] = 0x00;
                    outKeys[off + 1] = 0x00;
                    outKeys[off + 2] = 0x00;
                    outKeys[off + 3] = 0x00;
                }
            }

            HidProtocol.TransferBlock(dev, HidProtocol.CMD_SET_KEY, 512, outKeys, 1200, 1, delay);
            return new ApplyResult
            {
                Connection = dev.MatchedLabel,
                SocdEnabled = enableSocd,
                AppliedBlocks = string.Format("KEY_MATRIX ({0} slots SOCD)", slots.Count)
            };
        }
    }
}
