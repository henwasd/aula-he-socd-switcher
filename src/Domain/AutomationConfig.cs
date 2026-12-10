using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AulaSocdSwitcher
{
    public class DeviceFilter
    {
        public string Label { get; set; }
        public string Vid { get; set; }
        public string Pid { get; set; } // vazio ou "*" aceita qualquer PID do VID
        public string UsagePage { get; set; }
        public string Usage { get; set; } // vazio ou "*" aceita qualquer Usage
    }

    public class ProcessRule
    {
        public string ProcessName { get; set; }
        public string Action { get; set; }    // "DisableSocd" | "EnableSocd" | "ApplyProfile"
        public string ProfileId { get; set; } // usado quando Action == "ApplyProfile"
        public bool Enabled { get; set; }

        public static string NormalizeProcessName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string s = name.Trim();
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(0, s.Length - 4);
            return s.Trim();
        }
    }

    public class SocdIndicatorConfig
    {
        public bool Enabled { get; set; }
        public List<int> IndicatorSlots { get; set; }
        public string ColorWhenOn { get; set; }
        public int BrightnessWhenOn { get; set; }
        public string ColorWhenOff { get; set; }
        public int BrightnessWhenOff { get; set; }

        public static SocdIndicatorConfig CreateDefault()
        {
            return new SocdIndicatorConfig
            {
                Enabled = false,
                IndicatorSlots = new List<int>(),
                ColorWhenOn = "#FF0000",
                BrightnessWhenOn = 100,
                ColorWhenOff = "#0064FF",
                BrightnessWhenOff = 100
            };
        }

        public void Normalize()
        {
            if (IndicatorSlots == null) IndicatorSlots = new List<int>();
            if (string.IsNullOrEmpty(ColorWhenOn)) ColorWhenOn = "#FF0000";
            if (string.IsNullOrEmpty(ColorWhenOff)) ColorWhenOff = "#0064FF";
            BrightnessWhenOn = Math.Max(0, Math.Min(100, BrightnessWhenOn <= 0 ? 100 : BrightnessWhenOn));
            BrightnessWhenOff = Math.Max(0, Math.Min(100, BrightnessWhenOff <= 0 ? 100 : BrightnessWhenOff));
        }
    }

    public class AppConfig
    {
        public const string ACTION_DISABLE_SOCD = "DisableSocd";
        public const string ACTION_ENABLE_SOCD = "EnableSocd";
        public const string ACTION_APPLY_PROFILE = "ApplyProfile";
        public const string ACTION_KEEP_CURRENT = "KeepCurrent";

        // Schema v2+ (Hub Geral)
        public int SchemaVersion { get; set; }
        public string ActiveProfileId { get; set; }
        public SocdIndicatorConfig SocdIndicator { get; set; }

        // Compatibilidade de leitura com versoes v1.x (limpos ao salvar v2)
        public List<string> ProcessNames { get; set; }
        public string LedColorSocdOn { get; set; }
        public string LedColorSocdOff { get; set; }
        public List<int> LedAccentSlots { get; set; }

        public List<ProcessRule> ProcessRules { get; set; }
        public string DefaultWhenIdle { get; set; } // "EnableSocd" | "DisableSocd" | "KeepCurrent"
        public bool AutoMonitorEnabled { get; set; }
        public bool MinimizeToTrayOnClose { get; set; }
        public int PollIntervalMs { get; set; }
        public bool ShowNotifications { get; set; }
        public int ChunkDelayMs { get; set; }
        public List<DeviceFilter> Devices { get; set; }
        public List<SocdSlotEntry> AutoDetectedSocdSlots { get; set; }

        public static AppConfig CreateDefault()
        {
            return new AppConfig
            {
                SchemaVersion = 2,
                ActiveProfileId = "padrao",
                SocdIndicator = SocdIndicatorConfig.CreateDefault(),
                ProcessRules = new List<ProcessRule>
                {
                    new ProcessRule { ProcessName = "cs2", Action = ACTION_DISABLE_SOCD, Enabled = true }
                },
                DefaultWhenIdle = ACTION_ENABLE_SOCD,
                AutoMonitorEnabled = true,
                MinimizeToTrayOnClose = true,
                PollIntervalMs = 1500,
                ShowNotifications = true,
                ChunkDelayMs = 25,
                AutoDetectedSocdSlots = new List<SocdSlotEntry>(),
                Devices = CreateDefaultDevices()
            };
        }

        public static List<DeviceFilter> CreateDefaultDevices()
        {
            return new List<DeviceFilter>
            {
                // Dongles 2.4GHz AULA/SONiX HE (MINI60HE MAX, NOVA, F-series, etc.)
                new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF80)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF80", Usage = "0x0001" },
                new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF80:71)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF80", Usage = "0x0071" },
                new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF68)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF68", Usage = "0x0061" },
                new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFE / FF80)", Vid = "0x0C45", Pid = "0xFEFE", UsagePage = "0xFF80", Usage = "0x0001" },
                new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFE / FF68)", Vid = "0x0C45", Pid = "0xFEFE", UsagePage = "0xFF68", Usage = "0x0061" },
                // USB cabeado - SONiX 0x0C45 (MINI60HE MAX 0x80A1, etc.)
                new DeviceFilter { Label = "AULA/SONiX HE USB (0x0C45 / FF68)", Vid = "0x0C45", Pid = "*", UsagePage = "0xFF68", Usage = "0x0061" },
                new DeviceFilter { Label = "AULA/SONiX HE Wireless (0x0C45 / FF80)", Vid = "0x0C45", Pid = "*", UsagePage = "0xFF80", Usage = "*" },
                // USB cabeado - AULA 0x38A6 (linha HE 0x27xx / 0x29xx)
                new DeviceFilter { Label = "AULA HE USB (0x38A6 / FF68)", Vid = "0x38A6", Pid = "*", UsagePage = "0xFF68", Usage = "0x0061" }
            };
        }

        public static AppConfig LoadOrCreate(string path)
        {
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            if (File.Exists(path))
            {
                try
                {
                    string raw = File.ReadAllText(path);
                    if (raw.Length > 0 && raw[0] == '\uFEFF') raw = raw.Substring(1);
                    var cfg = ser.Deserialize<AppConfig>(raw);
                    if (cfg != null)
                    {
                        cfg.NormalizeLoaded();
                        return cfg;
                    }
                }
                catch { }
            }
            var def = CreateDefault();
            def.Save(path);
            return def;
        }

        public void NormalizeLoaded()
        {
            if (ProcessRules == null) ProcessRules = new List<ProcessRule>();
            if (ProcessRules.Count == 0 && ProcessNames != null && ProcessNames.Count > 0)
            {
                foreach (var pn in ProcessNames)
                {
                    string clean = ProcessRule.NormalizeProcessName(pn);
                    if (!string.IsNullOrEmpty(clean))
                        ProcessRules.Add(new ProcessRule { ProcessName = clean, Action = ACTION_DISABLE_SOCD, Enabled = true });
                }
            }

            if (string.IsNullOrEmpty(DefaultWhenIdle)) DefaultWhenIdle = ACTION_ENABLE_SOCD;
            if (string.IsNullOrEmpty(ActiveProfileId)) ActiveProfileId = "padrao";
            if (PollIntervalMs < 250) PollIntervalMs = 1500;
            if (ChunkDelayMs < 0) ChunkDelayMs = 25;
            if (Devices == null || Devices.Count == 0) Devices = CreateDefaultDevices();
            if (AutoDetectedSocdSlots == null) AutoDetectedSocdSlots = new List<SocdSlotEntry>();

            if (SocdIndicator == null) SocdIndicator = SocdIndicatorConfig.CreateDefault();
            SocdIndicator.Normalize();

            foreach (var r in ProcessRules)
            {
                r.ProcessName = ProcessRule.NormalizeProcessName(r.ProcessName);
                if (r.Action != ACTION_DISABLE_SOCD && r.Action != ACTION_ENABLE_SOCD && r.Action != ACTION_APPLY_PROFILE)
                    r.Action = ACTION_DISABLE_SOCD;
            }
        }

        public void Save(string path)
        {
            ProcessNames = null;
            LedColorSocdOn = null;
            LedColorSocdOff = null;
            LedAccentSlots = null;
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string json = JsonFormatter.Format(ser.Serialize(this));
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }

        public static int ParseHexOrWildcard(string s)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Trim() == "*") return -1;
            s = s.Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return Convert.ToInt32(s.Substring(2), 16);
            return Convert.ToInt32(s, 10);
        }
    }

    public static class JsonFormatter
    {
        public static string Format(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            var sb = new StringBuilder();
            bool inString = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\')) inString = !inString;
                if (!inString)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(' ', indent * 2);
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(' ', indent * 2);
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(' ', indent * 2);
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else if (!char.IsWhiteSpace(ch))
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
