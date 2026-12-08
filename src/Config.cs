using System;
using System.Collections.Generic;
using System.IO;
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

    public class SocdSlotEntry
    {
        public int Slot { get; set; }
        public int Mode { get; set; }
        public int Key1 { get; set; }
        public int Key2 { get; set; }
    }

    public class ProcessRule
    {
        public string ProcessName { get; set; }
        public string Action { get; set; } // "DisableSocd" | "EnableSocd"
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

    public class AppConfig
    {
        public const string ACTION_DISABLE_SOCD = "DisableSocd";
        public const string ACTION_ENABLE_SOCD = "EnableSocd";
        public const string ACTION_KEEP_CURRENT = "KeepCurrent";

        // Mantido para compatibilidade com versoes anteriores (v1.0.0)
        public List<string> ProcessNames { get; set; }

        // Regras por processo (v1.1+)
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
                ProcessRules = new List<ProcessRule>
                {
                    new ProcessRule { ProcessName = "cs2", Action = ACTION_DISABLE_SOCD, Enabled = true },
                    new ProcessRule { ProcessName = "VALORANT-Win64-Shipping", Action = ACTION_ENABLE_SOCD, Enabled = false }
                },
                DefaultWhenIdle = ACTION_ENABLE_SOCD,
                AutoMonitorEnabled = true,
                MinimizeToTrayOnClose = true,
                PollIntervalMs = 1500,
                ShowNotifications = true,
                ChunkDelayMs = 25,
                AutoDetectedSocdSlots = new List<SocdSlotEntry>(),
                Devices = new List<DeviceFilter>
                {
                    // Dongles 2.4GHz AULA/SONiX HE (MINI60HE MAX, NOVA, F-series, etc.)
                    new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF80)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF80", Usage = "0x0001" },
                    new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF80:71)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF80", Usage = "0x0071" },
                    new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFC / FF68)", Vid = "0x0C45", Pid = "0xFEFC", UsagePage = "0xFF68", Usage = "0x0061" },
                    new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFE / FF80)", Vid = "0x0C45", Pid = "0xFEFE", UsagePage = "0xFF80", Usage = "0x0001" },
                    new DeviceFilter { Label = "AULA/SONiX 2.4GHz Dongle (0xFEFE / FF68)", Vid = "0x0C45", Pid = "0xFEFE", UsagePage = "0xFF68", Usage = "0x0061" },
                    // USB cabeado - SONiX 0x0C45 (MINI60HE MAX 0x80A1, 0x80A2, 0x80B2, 0x8032, etc.)
                    new DeviceFilter { Label = "AULA/SONiX HE USB (0x0C45 / FF68)", Vid = "0x0C45", Pid = "*", UsagePage = "0xFF68", Usage = "0x0061" },
                    new DeviceFilter { Label = "AULA/SONiX HE Wireless (0x0C45 / FF80)", Vid = "0x0C45", Pid = "*", UsagePage = "0xFF80", Usage = "*" },
                    // USB cabeado - AULA 0x38A6 (linha HE 0x27xx / 0x29xx)
                    new DeviceFilter { Label = "AULA HE USB (0x38A6 / FF68)", Vid = "0x38A6", Pid = "*", UsagePage = "0xFF68", Usage = "0x0061" }
                }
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
                    var cfg = ser.Deserialize<AppConfig>(raw);
                    if (cfg != null)
                    {
                        bool migrated = false;
                        if (cfg.ProcessRules == null || cfg.ProcessRules.Count == 0)
                        {
                            cfg.ProcessRules = new List<ProcessRule>();
                            if (cfg.ProcessNames != null && cfg.ProcessNames.Count > 0)
                            {
                                foreach (var pn in cfg.ProcessNames)
                                {
                                    string clean = ProcessRule.NormalizeProcessName(pn);
                                    if (!string.IsNullOrEmpty(clean))
                                        cfg.ProcessRules.Add(new ProcessRule { ProcessName = clean, Action = ACTION_DISABLE_SOCD, Enabled = true });
                                }
                            }
                            if (cfg.ProcessRules.Count == 0)
                                cfg.ProcessRules = CreateDefault().ProcessRules;
                            cfg.AutoMonitorEnabled = true;
                            cfg.MinimizeToTrayOnClose = true;
                            migrated = true;
                        }
                        if (string.IsNullOrEmpty(cfg.DefaultWhenIdle))
                        {
                            cfg.DefaultWhenIdle = ACTION_ENABLE_SOCD;
                            migrated = true;
                        }
                        if (cfg.PollIntervalMs < 250) cfg.PollIntervalMs = 1500;
                        if (cfg.ChunkDelayMs < 0) cfg.ChunkDelayMs = 25;
                        if (cfg.Devices == null || cfg.Devices.Count == 0) cfg.Devices = CreateDefault().Devices;
                        if (cfg.AutoDetectedSocdSlots == null) cfg.AutoDetectedSocdSlots = new List<SocdSlotEntry>();

                        // Normaliza nomes e acoes
                        foreach (var r in cfg.ProcessRules)
                        {
                            r.ProcessName = ProcessRule.NormalizeProcessName(r.ProcessName);
                            if (r.Action != ACTION_DISABLE_SOCD && r.Action != ACTION_ENABLE_SOCD)
                                r.Action = ACTION_DISABLE_SOCD;
                        }

                        if (migrated) cfg.Save(path);
                        return cfg;
                    }
                }
                catch { }
            }
            var def = CreateDefault();
            def.Save(path);
            return def;
        }

        public void Save(string path)
        {
            ProcessNames = null; // usa apenas ProcessRules no formato novo
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string json = JsonFormatter.Format(ser.Serialize(this));
            File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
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
            var sb = new System.Text.StringBuilder();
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
