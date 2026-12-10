using System;
using System.Collections.Generic;

namespace AulaSocdSwitcher
{
    public class HidInterfaceInfo
    {
        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        public ushort VersionNumber { get; set; }
        public string Product { get; set; }
        public ushort UsagePage { get; set; }
        public ushort Usage { get; set; }
        public ushort InputReportLength { get; set; }
        public ushort OutputReportLength { get; set; }
        public ushort FeatureReportLength { get; set; }
        public string DevicePath { get; set; }
        public string MatchedLabel { get; set; }
    }

    public class DeviceInfo
    {
        public string ConnectionLabel { get; set; }
        public string Product { get; set; }
        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        public string FirmwareVersion { get; set; }
        public byte WorkMode { get; set; }
        public int BatteryPercent { get; set; }
        public bool Charging { get; set; }
    }

    public class SocdSlotEntry
    {
        public int Slot { get; set; }
        public int Mode { get; set; }
        public int Key1 { get; set; }
        public int Key2 { get; set; }

        public SocdSlotEntry Clone()
        {
            return new SocdSlotEntry { Slot = Slot, Mode = Mode, Key1 = Key1, Key2 = Key2 };
        }
    }

    public class PinnedKeyColor
    {
        public int Slot { get; set; }
        public string Hex { get; set; }
        public int? Brightness { get; set; } // 0..100 (null = 100%)

        public int GetBrightness()
        {
            if (!Brightness.HasValue) return 100;
            return Math.Max(0, Math.Min(100, Brightness.Value));
        }

        public PinnedKeyColor Clone()
        {
            return new PinnedKeyColor { Slot = Slot, Hex = Hex, Brightness = GetBrightness() };
        }
    }

    public class NativeLedModeInfo
    {
        public byte ModeId { get; private set; }
        public string Name { get; private set; }

        public NativeLedModeInfo(byte modeId, string name)
        {
            ModeId = modeId;
            Name = name;
        }

        public override string ToString()
        {
            return string.Format("{0} — {1}", ModeId, Name);
        }

        public static readonly NativeLedModeInfo[] AllHfdModes = new NativeLedModeInfo[]
        {
            new NativeLedModeInfo(1, "Cor Fixa (Firmware)"),
            new NativeLedModeInfo(2, "Respiração"),
            new NativeLedModeInfo(3, "Onda Arco-íris"),
            new NativeLedModeInfo(4, "Espectro Cíclico"),
            new NativeLedModeInfo(5, "Ondulação"),
            new NativeLedModeInfo(6, "Reativo ao Toque"),
            new NativeLedModeInfo(7, "Trilha de Luz"),
            new NativeLedModeInfo(8, "Estrelas Cintilantes"),
            new NativeLedModeInfo(9, "Chuva Digital"),
            new NativeLedModeInfo(10, "Neon Fluorescente"),
            new NativeLedModeInfo(11, "Fluxo Misto"),
            new NativeLedModeInfo(12, "Varredura Horizontal"),
            new NativeLedModeInfo(13, "Vórtice"),
            new NativeLedModeInfo(14, "Laser"),
            new NativeLedModeInfo(15, "Pulso Radial"),
            new NativeLedModeInfo(16, "Espiral"),
            new NativeLedModeInfo(17, "Serpente"),
            new NativeLedModeInfo(18, "Brilho Reverso"),
            new NativeLedModeInfo(19, "Aurora")
        };
    }

    public class LedLayerConfig
    {
        public const string MODE_CUSTOM = "Custom";
        public const string MODE_NATIVE = "Native";
        public const string MODE_USB_LIVE = "UsbLive";

        public string ModeType { get; set; }      // "Custom" | "Native" | "UsbLive"
        public string Effect { get; set; }        // "Static" | "RainbowWave" | "SpectrumCycle" | "Breathing" | "DualWave" | "Rain" | "Starlight" | "PulseCenter"
        public string Color1 { get; set; }
        public string Color2 { get; set; }
        public int Speed { get; set; }            // 1..10 (UsbLive)
        public int Brightness { get; set; }       // 0..5 (hardware ceiling; 5 = 100% for Custom)
        public int? BgBrightness { get; set; }    // 0..100

        // Efeitos nativos do firmware (modes 1..19, funcionam tanto no dongle quanto no cabo USB)
        public int NativeMode { get; set; }       // 1..19
        public int NativeSpeed { get; set; }      // 0..5
        public int NativeBrightness { get; set; } // 0..5
        public int NativeDirection { get; set; }  // 0..1
        public bool NativeRandomColor { get; set; }

        public List<PinnedKeyColor> PinnedKeys { get; set; }

        public string GetEffectiveModeType()
        {
            if (string.Equals(ModeType, MODE_NATIVE, StringComparison.OrdinalIgnoreCase))
                return MODE_NATIVE;
            if (string.Equals(ModeType, MODE_USB_LIVE, StringComparison.OrdinalIgnoreCase))
                return MODE_USB_LIVE;
            if (string.IsNullOrEmpty(ModeType) && !string.IsNullOrEmpty(Effect)
                && !string.Equals(Effect, "Static", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(Effect, "Off", StringComparison.OrdinalIgnoreCase))
            {
                return MODE_USB_LIVE;
            }
            return MODE_CUSTOM;
        }

        public int GetBgBrightness()
        {
            if (!BgBrightness.HasValue) return 100;
            return Math.Max(0, Math.Min(100, BgBrightness.Value));
        }

        public bool IsUsbLiveAnimated()
        {
            return GetEffectiveModeType() == MODE_USB_LIVE
                && !string.IsNullOrEmpty(Effect)
                && !string.Equals(Effect, "Static", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(Effect, "Off", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsNativeFirmwareMode()
        {
            return GetEffectiveModeType() == MODE_NATIVE;
        }

        public bool IsAnimated()
        {
            return IsUsbLiveAnimated();
        }

        public void NormalizeDefaults()
        {
            ModeType = GetEffectiveModeType();
            if (string.IsNullOrEmpty(Effect) || string.Equals(Effect, "Off", StringComparison.OrdinalIgnoreCase))
                Effect = "Static";
            if (string.IsNullOrEmpty(Color1)) Color1 = "#FFFFFF";
            if (string.IsNullOrEmpty(Color2)) Color2 = "#0064FF";
            if (Speed < 1 || Speed > 10) Speed = 5;
            if (Brightness < 0 || Brightness > 5) Brightness = 5;
            if (!BgBrightness.HasValue) BgBrightness = 100;
            if (NativeMode < 1 || NativeMode > 19) NativeMode = 1;
            if (NativeSpeed < 0 || NativeSpeed > 5) NativeSpeed = 3;
            if (NativeBrightness < 0 || NativeBrightness > 5) NativeBrightness = 5;
            if (NativeDirection != 0 && NativeDirection != 1) NativeDirection = 0;
            if (PinnedKeys == null) PinnedKeys = new List<PinnedKeyColor>();
        }

        public LedLayerConfig Clone()
        {
            NormalizeDefaults();
            var copy = new LedLayerConfig
            {
                ModeType = ModeType,
                Effect = Effect,
                Color1 = Color1,
                Color2 = Color2,
                Speed = Speed,
                Brightness = Brightness,
                BgBrightness = GetBgBrightness(),
                NativeMode = NativeMode,
                NativeSpeed = NativeSpeed,
                NativeBrightness = NativeBrightness,
                NativeDirection = NativeDirection,
                NativeRandomColor = NativeRandomColor,
                PinnedKeys = new List<PinnedKeyColor>()
            };
            foreach (var pk in PinnedKeys)
                copy.PinnedKeys.Add(pk.Clone());
            return copy;
        }

        public static LedLayerConfig CreateDefaultStatic()
        {
            return new LedLayerConfig
            {
                ModeType = MODE_CUSTOM,
                Effect = "Static",
                Color1 = "#FFFFFF",
                Color2 = "#0064FF",
                Speed = 5,
                Brightness = 5,
                BgBrightness = 100,
                NativeMode = 1,
                NativeSpeed = 3,
                NativeBrightness = 5,
                NativeDirection = 0,
                NativeRandomColor = true,
                PinnedKeys = new List<PinnedKeyColor>()
            };
        }
    }

    public class ApplyResult
    {
        public string Connection { get; set; }
        public bool SocdEnabled { get; set; }
        public string ProfileName { get; set; }
        public string AppliedBlocks { get; set; }
    }

    public class GameModeSettings
    {
        public static readonly string[] ReportRateLabels = new string[]
        {
            "125 Hz",
            "250 Hz",
            "500 Hz",
            "1000 Hz (1K)",
            "2000 Hz (2K)",
            "4000 Hz (4K)",
            "8000 Hz (8K)"
        };

        public bool DisableWinKey { get; set; }
        public bool DisableAltTab { get; set; }
        public bool DisableAltF4 { get; set; }
        public int SleepTimeMinutes { get; set; }   // 0..30 (0 = nunca desligar)
        public int ReportRateIndex { get; set; }    // 0..6
        public int SystemMode { get; set; }         // 0=Windows, 1=macOS
        public double TopDeadZoneMm { get; set; }   // 0.00..1.00
        public double BottomDeadZoneMm { get; set; }// 0.00..1.00
        public bool StabilityMode { get; set; }
        public bool AutoCalibration { get; set; }
        public bool NkroEnabled { get; set; }
        public byte[] RawBase56 { get; set; }

        public static GameModeSettings FromBytes(byte[] raw56)
        {
            byte[] buf = new byte[56];
            if (raw56 != null && raw56.Length > 0)
                Array.Copy(raw56, buf, Math.Min(56, raw56.Length));

            byte locks = buf[1];
            return new GameModeSettings
            {
                RawBase56 = buf,
                DisableWinKey = (locks & 0x01) != 0,
                DisableAltTab = (locks & 0x02) != 0,
                DisableAltF4 = (locks & 0x04) != 0,
                SleepTimeMinutes = Math.Max(0, Math.Min(30, (int)buf[3])),
                ReportRateIndex = Math.Max(0, Math.Min(6, (int)buf[5])),
                SystemMode = buf[6] == 1 ? 1 : 0,
                TopDeadZoneMm = Math.Max(0.0, Math.Min(1.0, buf[8] / 100.0)),
                BottomDeadZoneMm = Math.Max(0.0, Math.Min(1.0, buf[9] / 100.0)),
                StabilityMode = buf[11] != 0,
                AutoCalibration = buf[14] != 0,
                NkroEnabled = buf[17] != 0
            };
        }

        public byte[] ToBytes()
        {
            byte[] buf = new byte[56];
            if (RawBase56 != null && RawBase56.Length > 0)
                Array.Copy(RawBase56, buf, Math.Min(56, RawBase56.Length));

            buf[1] = (byte)((DisableWinKey ? 1 : 0) | (DisableAltTab ? 2 : 0) | (DisableAltF4 ? 4 : 0));
            buf[3] = (byte)Math.Max(0, Math.Min(30, SleepTimeMinutes));
            buf[5] = (byte)Math.Max(0, Math.Min(6, ReportRateIndex));
            buf[6] = (byte)(SystemMode == 1 ? 1 : 0);
            buf[8] = (byte)Math.Max(0, Math.Min(100, (int)Math.Round(TopDeadZoneMm * 100.0)));
            buf[9] = (byte)Math.Max(0, Math.Min(100, (int)Math.Round(BottomDeadZoneMm * 100.0)));
            buf[11] = (byte)(StabilityMode ? 1 : 0);
            buf[14] = (byte)(AutoCalibration ? 1 : 0);
            buf[17] = (byte)(NkroEnabled ? 1 : 0);
            return buf;
        }
    }

    public class MagneticRtKeyConfig
    {
        public int Slot { get; set; }
        public byte AxisType { get; set; }
        public bool RapidTriggerEnabled { get; set; }
        public bool ContinuousRt { get; set; }  // IsWholeFast (bit 0)
        public bool RampageMode { get; set; }   // IsRampageMode (bit 1)
        public double ActuationMm { get; set; } // 0.10..3.80 (or 0 if unconfigured)
        public double PressRtMm { get; set; }   // 0.00..2.00
        public double ReleaseRtMm { get; set; } // 0.00..2.00
    }

    public class MagneticRtTable
    {
        public byte[] Raw1024 { get; private set; }
        public byte DominantAxisType { get; private set; }

        private MagneticRtTable(byte[] raw1024, byte dominantAxisType)
        {
            Raw1024 = raw1024;
            DominantAxisType = dominantAxisType;
        }

        public static MagneticRtTable FromBytes(byte[] raw1024)
        {
            byte[] buf = new byte[1024];
            if (raw1024 != null && raw1024.Length > 0)
                Array.Copy(raw1024, buf, Math.Min(1024, raw1024.Length));

            byte dominant = 5;
            for (int i = 0; i < 128; i++)
            {
                byte ax = buf[i * 8];
                if (ax != 0)
                {
                    dominant = ax;
                    break;
                }
            }
            return new MagneticRtTable(buf, dominant);
        }

        public MagneticRtKeyConfig GetKey(int slot)
        {
            if (slot < 0 || slot >= 128)
                return new MagneticRtKeyConfig { Slot = slot, AxisType = DominantAxisType };

            int o = slot * 8;
            byte ax = Raw1024[o];
            byte flags = Raw1024[o + 1];
            int trigRaw = Raw1024[o + 2] | (Raw1024[o + 3] << 8);
            int pressRaw = Raw1024[o + 4] | (Raw1024[o + 5] << 8);
            int relRaw = Raw1024[o + 6] | (Raw1024[o + 7] << 8);

            return new MagneticRtKeyConfig
            {
                Slot = slot,
                AxisType = ax,
                ContinuousRt = (flags & 0x01) != 0,
                RampageMode = (flags & 0x02) != 0,
                ActuationMm = trigRaw / 100.0,
                PressRtMm = pressRaw / 100.0,
                ReleaseRtMm = relRaw / 100.0,
                RapidTriggerEnabled = pressRaw > 0 && relRaw > 0
            };
        }

        public void SetKey(MagneticRtKeyConfig cfg)
        {
            if (cfg == null || cfg.Slot < 0 || cfg.Slot >= 128) return;
            int o = cfg.Slot * 8;

            byte existingAxis = Raw1024[o];
            byte axis = existingAxis != 0 ? existingAxis : (cfg.AxisType != 0 ? cfg.AxisType : DominantAxisType);
            if (axis == 0) axis = 5;

            double actClamped = Math.Max(0.10, Math.Min(3.80, cfg.ActuationMm));
            int trigRaw = (int)Math.Round(actClamped * 100.0);

            int pressRaw = 0;
            int relRaw = 0;
            byte flags = 0;
            if (cfg.RapidTriggerEnabled)
            {
                pressRaw = (int)Math.Round(Math.Max(0.02, Math.Min(2.00, cfg.PressRtMm)) * 100.0);
                relRaw = (int)Math.Round(Math.Max(0.02, Math.Min(2.00, cfg.ReleaseRtMm)) * 100.0);
                if (cfg.ContinuousRt) flags |= 0x01;
                if (cfg.RampageMode) flags |= 0x02;
            }

            Raw1024[o] = axis;
            Raw1024[o + 1] = flags;
            Raw1024[o + 2] = (byte)(trigRaw & 0xFF);
            Raw1024[o + 3] = (byte)((trigRaw >> 8) & 0xFF);
            Raw1024[o + 4] = (byte)(pressRaw & 0xFF);
            Raw1024[o + 5] = (byte)((pressRaw >> 8) & 0xFF);
            Raw1024[o + 6] = (byte)(relRaw & 0xFF);
            Raw1024[o + 7] = (byte)((relRaw >> 8) & 0xFF);
        }

        public byte[] ToBytes()
        {
            return (byte[])Raw1024.Clone();
        }
    }

    public class HidKeyOption
    {
        public ushort Code { get; private set; }
        public string Label { get; private set; }
        public string ShortLabel { get; private set; }

        public HidKeyOption(ushort code, string label, string shortLabel)
        {
            Code = code;
            Label = label;
            ShortLabel = shortLabel;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    public static class HidKeyCatalog
    {
        public static readonly HidKeyOption[] KeyboardKeys = new HidKeyOption[]
        {
            new HidKeyOption(0x04, "A", "A"),
            new HidKeyOption(0x05, "B", "B"),
            new HidKeyOption(0x06, "C", "C"),
            new HidKeyOption(0x07, "D", "D"),
            new HidKeyOption(0x08, "E", "E"),
            new HidKeyOption(0x09, "F", "F"),
            new HidKeyOption(0x0A, "G", "G"),
            new HidKeyOption(0x0B, "H", "H"),
            new HidKeyOption(0x0C, "I", "I"),
            new HidKeyOption(0x0D, "J", "J"),
            new HidKeyOption(0x0E, "K", "K"),
            new HidKeyOption(0x0F, "L", "L"),
            new HidKeyOption(0x10, "M", "M"),
            new HidKeyOption(0x11, "N", "N"),
            new HidKeyOption(0x12, "O", "O"),
            new HidKeyOption(0x13, "P", "P"),
            new HidKeyOption(0x14, "Q", "Q"),
            new HidKeyOption(0x15, "R", "R"),
            new HidKeyOption(0x16, "S", "S"),
            new HidKeyOption(0x17, "T", "T"),
            new HidKeyOption(0x18, "U", "U"),
            new HidKeyOption(0x19, "V", "V"),
            new HidKeyOption(0x1A, "W", "W"),
            new HidKeyOption(0x1B, "X", "X"),
            new HidKeyOption(0x1C, "Y", "Y"),
            new HidKeyOption(0x1D, "Z", "Z"),
            new HidKeyOption(0x1E, "1", "1"),
            new HidKeyOption(0x1F, "2", "2"),
            new HidKeyOption(0x20, "3", "3"),
            new HidKeyOption(0x21, "4", "4"),
            new HidKeyOption(0x22, "5", "5"),
            new HidKeyOption(0x23, "6", "6"),
            new HidKeyOption(0x24, "7", "7"),
            new HidKeyOption(0x25, "8", "8"),
            new HidKeyOption(0x26, "9", "9"),
            new HidKeyOption(0x27, "0", "0"),
            new HidKeyOption(0x28, "Enter", "Ent"),
            new HidKeyOption(0x29, "Esc", "Esc"),
            new HidKeyOption(0x2A, "Backspace", "Bksp"),
            new HidKeyOption(0x2B, "Tab", "Tab"),
            new HidKeyOption(0x2C, "Espaço (Space)", "Spc"),
            new HidKeyOption(0x2D, "- / _", "-"),
            new HidKeyOption(0x2E, "= / +", "="),
            new HidKeyOption(0x2F, "[ / {", "["),
            new HidKeyOption(0x30, "] / }", "]"),
            new HidKeyOption(0x31, "\\ / |", "\\"),
            new HidKeyOption(0x33, "; / :", ";"),
            new HidKeyOption(0x34, "' / \"", "'"),
            new HidKeyOption(0x35, "` / ~ (Aspas)", "~"),
            new HidKeyOption(0x36, ", / <", ","),
            new HidKeyOption(0x37, ". / >", "."),
            new HidKeyOption(0x38, "/ / ?", "/"),
            new HidKeyOption(0x39, "Caps Lock", "Caps"),
            new HidKeyOption(0x3A, "F1", "F1"),
            new HidKeyOption(0x3B, "F2", "F2"),
            new HidKeyOption(0x3C, "F3", "F3"),
            new HidKeyOption(0x3D, "F4", "F4"),
            new HidKeyOption(0x3E, "F5", "F5"),
            new HidKeyOption(0x3F, "F6", "F6"),
            new HidKeyOption(0x40, "F7", "F7"),
            new HidKeyOption(0x41, "F8", "F8"),
            new HidKeyOption(0x42, "F9", "F9"),
            new HidKeyOption(0x43, "F10", "F10"),
            new HidKeyOption(0x44, "F11", "F11"),
            new HidKeyOption(0x45, "F12", "F12"),
            new HidKeyOption(0x46, "Print Screen", "PrtSc"),
            new HidKeyOption(0x47, "Scroll Lock", "ScrLk"),
            new HidKeyOption(0x48, "Pause / Break", "Pause"),
            new HidKeyOption(0x49, "Insert", "Ins"),
            new HidKeyOption(0x4A, "Home", "Home"),
            new HidKeyOption(0x4B, "Page Up", "PgUp"),
            new HidKeyOption(0x4C, "Delete", "Del"),
            new HidKeyOption(0x4D, "End", "End"),
            new HidKeyOption(0x4E, "Page Down", "PgDn"),
            new HidKeyOption(0x4F, "Seta Direita (→)", "→"),
            new HidKeyOption(0x50, "Seta Esquerda (←)", "←"),
            new HidKeyOption(0x51, "Seta Baixo (↓)", "↓"),
            new HidKeyOption(0x52, "Seta Cima (↑)", "↑"),
            new HidKeyOption(0x65, "Menu (App)", "Menu"),
            new HidKeyOption(0xE0, "Ctrl Esquerdo", "LCtrl"),
            new HidKeyOption(0xE1, "Shift Esquerdo", "LShf"),
            new HidKeyOption(0xE2, "Alt Esquerdo", "LAlt"),
            new HidKeyOption(0xE3, "Win Esquerdo", "LWin"),
            new HidKeyOption(0xE4, "Ctrl Direito", "RCtrl"),
            new HidKeyOption(0xE5, "Shift Direito", "RShf"),
            new HidKeyOption(0xE6, "Alt Direito", "RAlt"),
            new HidKeyOption(0xE7, "Win Direito", "RWin")
        };

        public static readonly HidKeyOption[] ConsumerKeys = new HidKeyOption[]
        {
            new HidKeyOption(0x00E9, "Aumentar Volume", "Vol+"),
            new HidKeyOption(0x00EA, "Diminuir Volume", "Vol-"),
            new HidKeyOption(0x00E2, "Mudo (Mute)", "Mudo"),
            new HidKeyOption(0x00CD, "Play / Pause", "Play"),
            new HidKeyOption(0x00B5, "Próxima Faixa", "Próx"),
            new HidKeyOption(0x00B6, "Faixa Anterior", "Ant"),
            new HidKeyOption(0x00B7, "Parar Mídia (Stop)", "Stop"),
            new HidKeyOption(0x0192, "Calculadora", "Calc")
        };

        public static readonly HidKeyOption[] MouseButtons = new HidKeyOption[]
        {
            new HidKeyOption(0x01, "Botão Esquerdo (M1)", "M1"),
            new HidKeyOption(0x02, "Botão Direito (M2)", "M2"),
            new HidKeyOption(0x04, "Botão do Meio (M3)", "M3"),
            new HidKeyOption(0x08, "Voltar (M4)", "M4"),
            new HidKeyOption(0x10, "Avançar (M5)", "M5")
        };

        public static string GetKeyboardLabel(byte hid)
        {
            for (int i = 0; i < KeyboardKeys.Length; i++)
                if (KeyboardKeys[i].Code == hid) return KeyboardKeys[i].Label;
            return string.Format("HID 0x{0:X2}", hid);
        }

        public static string GetKeyboardShort(byte hid)
        {
            for (int i = 0; i < KeyboardKeys.Length; i++)
                if (KeyboardKeys[i].Code == hid) return KeyboardKeys[i].ShortLabel;
            return string.Format("0x{0:X2}", hid);
        }

        public static string GetConsumerLabel(ushort usage)
        {
            for (int i = 0; i < ConsumerKeys.Length; i++)
                if (ConsumerKeys[i].Code == usage) return ConsumerKeys[i].Label;
            return string.Format("Mídia 0x{0:X4}", usage);
        }

        public static string GetConsumerShort(ushort usage)
        {
            for (int i = 0; i < ConsumerKeys.Length; i++)
                if (ConsumerKeys[i].Code == usage) return ConsumerKeys[i].ShortLabel;
            return "Mídia";
        }

        public static string GetMouseLabel(byte mask)
        {
            for (int i = 0; i < MouseButtons.Length; i++)
                if (MouseButtons[i].Code == mask) return MouseButtons[i].Label;
            return string.Format("Mouse 0x{0:X2}", mask);
        }

        public static string GetMouseShort(byte mask)
        {
            for (int i = 0; i < MouseButtons.Length; i++)
                if (MouseButtons[i].Code == mask) return MouseButtons[i].ShortLabel;
            return "Mouse";
        }
    }

    public class SocdModeInfo
    {
        public byte Mode { get; private set; }
        public string Name { get; private set; }

        public SocdModeInfo(byte mode, string name)
        {
            Mode = mode;
            Name = name;
        }

        public override string ToString()
        {
            return Name;
        }

        public static readonly SocdModeInfo[] AllModes = new SocdModeInfo[]
        {
            new SocdModeInfo(3, "Última tecla (Snap Tap)"),
            new SocdModeInfo(1, "Prioridade absoluta à Tecla 1"),
            new SocdModeInfo(2, "Prioridade absoluta à Tecla 2"),
            new SocdModeInfo(4, "Neutro (ambas cancelam)")
        };

        public static string GetLabel(int mode)
        {
            for (int i = 0; i < AllModes.Length; i++)
                if (AllModes[i].Mode == mode) return AllModes[i].Name;
            return string.Format("Modo {0}", mode);
        }
    }

    public class KeySlotEntry
    {
        public int Slot { get; set; }
        public byte PageType { get; set; }
        public byte Param1 { get; set; }
        public byte Param2 { get; set; }
        public byte Param3 { get; set; }

        public bool IsDefault { get { return PageType == 0 && Param1 == 0 && Param2 == 0 && Param3 == 0; } }
        public bool IsMouse { get { return PageType == 0x01; } }
        public bool IsDisabled { get { return PageType == 0x02 && Param2 == 0; } }
        public bool IsKeyboard { get { return PageType == 0x02 && Param2 != 0; } }
        public bool IsConsumer { get { return PageType == 0x03; } }
        public bool IsSocd { get { return PageType == 0x0B; } }
        public bool IsFirmwareFunc { get { return PageType == 0x0D || PageType >= 0x80; } }

        public ushort ConsumerUsage
        {
            get { return (ushort)(Param1 | (Param2 << 8)); }
        }

        public byte EffectiveMouseMask
        {
            get { return Param2 != 0 ? Param2 : Param1; }
        }

        public string GetShortBadge()
        {
            if (IsDefault) return "";
            if (IsDisabled) return "OFF";
            if (IsKeyboard)
            {
                if (Param2 == 0xAF) return "ESP";
                return HidKeyCatalog.GetKeyboardShort(Param2);
            }
            if (IsConsumer) return HidKeyCatalog.GetConsumerShort(ConsumerUsage);
            if (IsMouse) return HidKeyCatalog.GetMouseShort(EffectiveMouseMask);
            if (IsSocd) return "SOCD";
            if (IsFirmwareFunc) return "FN*";
            return "ADV";
        }

        public string GetFriendlyDescription()
        {
            if (IsDefault) return "Padrão de fábrica";
            if (IsDisabled) return "Desativada";
            if (IsKeyboard)
            {
                if (Param2 == 0xAF) return "Especial (0xAF)";
                return "Tecla: " + HidKeyCatalog.GetKeyboardLabel(Param2);
            }
            if (IsConsumer) return "Mídia: " + HidKeyCatalog.GetConsumerLabel(ConsumerUsage);
            if (IsMouse) return "Mouse: " + HidKeyCatalog.GetMouseLabel(EffectiveMouseMask);
            if (IsSocd)
            {
                return string.Format("SOCD ({0} <-> {1}) — {2}",
                    HidKeyCatalog.GetKeyboardShort(Param2),
                    HidKeyCatalog.GetKeyboardShort(Param3),
                    SocdModeInfo.GetLabel(Param1));
            }
            if (IsFirmwareFunc)
                return string.Format("Função interna (0x{0:X2} {1:X2} {2:X2} {3:X2})", PageType, Param1, Param2, Param3);
            return string.Format("Avançado (0x{0:X2})", PageType);
        }
    }

    public class SocdPairSummary
    {
        public int Slot1 { get; set; }
        public int Slot2 { get; set; }
        public byte Key1 { get; set; }
        public byte Key2 { get; set; }
        public byte Mode { get; set; }
        public string Label1 { get; set; }
        public string Label2 { get; set; }

        public override string ToString()
        {
            string l1 = string.IsNullOrEmpty(Label1) ? HidKeyCatalog.GetKeyboardShort(Key1) : Label1;
            string l2 = string.IsNullOrEmpty(Label2) ? HidKeyCatalog.GetKeyboardShort(Key2) : Label2;
            return string.Format("{0} <-> {1}  |  {2}", l1, l2, SocdModeInfo.GetLabel(Mode));
        }
    }

    public class KeyMatrixTable
    {
        public byte[] Raw512 { get; private set; }

        private KeyMatrixTable(byte[] raw512)
        {
            Raw512 = raw512;
        }

        public static KeyMatrixTable FromBytes(byte[] raw512)
        {
            byte[] buf = new byte[512];
            if (raw512 != null && raw512.Length > 0)
                Array.Copy(raw512, buf, Math.Min(512, raw512.Length));
            return new KeyMatrixTable(buf);
        }

        public KeySlotEntry GetSlot(int slot)
        {
            if (slot < 0 || slot >= 128)
                return new KeySlotEntry { Slot = slot };

            int off = slot * 4;
            return new KeySlotEntry
            {
                Slot = slot,
                PageType = Raw512[off],
                Param1 = Raw512[off + 1],
                Param2 = Raw512[off + 2],
                Param3 = Raw512[off + 3]
            };
        }

        public void SetDefault(int slot)
        {
            if (slot < 0 || slot >= 128) return;
            int off = slot * 4;
            Raw512[off] = 0;
            Raw512[off + 1] = 0;
            Raw512[off + 2] = 0;
            Raw512[off + 3] = 0;
        }

        public void SetKeyboardKey(int slot, byte hidUsage)
        {
            if (slot < 0 || slot >= 128) return;
            int off = slot * 4;
            Raw512[off] = 0x02;
            Raw512[off + 1] = 0x00;
            Raw512[off + 2] = hidUsage;
            Raw512[off + 3] = 0x00;
        }

        public void SetDisabled(int slot)
        {
            if (slot < 0 || slot >= 128) return;
            int off = slot * 4;
            Raw512[off] = 0x02;
            Raw512[off + 1] = 0x00;
            Raw512[off + 2] = 0x00;
            Raw512[off + 3] = 0x00;
        }

        public void SetConsumerKey(int slot, ushort usage)
        {
            if (slot < 0 || slot >= 128) return;
            int off = slot * 4;
            Raw512[off] = 0x03;
            Raw512[off + 1] = (byte)(usage & 0xFF);
            Raw512[off + 2] = (byte)((usage >> 8) & 0xFF);
            Raw512[off + 3] = 0x00;
        }

        public void SetMouseButton(int slot, byte btnMask)
        {
            if (slot < 0 || slot >= 128) return;
            int off = slot * 4;
            Raw512[off] = 0x01;
            Raw512[off + 1] = 0x01;
            Raw512[off + 2] = btnMask;
            Raw512[off + 3] = 0x00;
        }

        public void SetSocdPair(int slot1, int slot2, byte hidKey1, byte hidKey2, byte mode)
        {
            if (slot1 < 0 || slot1 >= 128 || slot2 < 0 || slot2 >= 128 || slot1 == slot2)
                throw new ArgumentException("Selecione duas teclas físicas diferentes para o par SOCD.");

            byte validMode = (mode >= 1 && mode <= 4) ? mode : (byte)3;
            int o1 = slot1 * 4;
            Raw512[o1] = 0x0B;
            Raw512[o1 + 1] = validMode;
            Raw512[o1 + 2] = hidKey1;
            Raw512[o1 + 3] = hidKey2;

            int o2 = slot2 * 4;
            Raw512[o2] = 0x0B;
            Raw512[o2 + 1] = validMode;
            Raw512[o2 + 2] = hidKey1;
            Raw512[o2 + 3] = hidKey2;
        }

        public void RemoveSocdPair(int slot1, int slot2)
        {
            if (slot1 >= 0 && slot1 < 128 && Raw512[slot1 * 4] == 0x0B)
                SetDefault(slot1);
            if (slot2 >= 0 && slot2 < 128 && Raw512[slot2 * 4] == 0x0B)
                SetDefault(slot2);
        }

        public List<SocdPairSummary> ListSocdPairs(KeyboardLayout layout)
        {
            var socd = new List<SocdSlotEntry>();
            for (int i = 0; i < 128; i++)
            {
                int off = i * 4;
                if (Raw512[off] == 0x0B)
                {
                    socd.Add(new SocdSlotEntry
                    {
                        Slot = i,
                        Mode = Raw512[off + 1],
                        Key1 = Raw512[off + 2],
                        Key2 = Raw512[off + 3]
                    });
                }
            }

            var pairs = new List<SocdPairSummary>();
            var used = new bool[socd.Count];
            for (int i = 0; i < socd.Count; i++)
            {
                if (used[i]) continue;
                var a = socd[i];
                int partnerIdx = -1;
                for (int j = i + 1; j < socd.Count; j++)
                {
                    if (used[j]) continue;
                    var b = socd[j];
                    if (a.Mode == b.Mode && a.Key1 == b.Key1 && a.Key2 == b.Key2)
                    {
                        partnerIdx = j;
                        break;
                    }
                }

                used[i] = true;
                int slot2 = -1;
                if (partnerIdx >= 0)
                {
                    used[partnerIdx] = true;
                    slot2 = socd[partnerIdx].Slot;
                }

                KeyCoord c1 = layout != null ? layout.FindBySlot(a.Slot) : null;
                KeyCoord c2 = (layout != null && slot2 >= 0) ? layout.FindBySlot(slot2) : null;

                pairs.Add(new SocdPairSummary
                {
                    Slot1 = a.Slot,
                    Slot2 = slot2,
                    Key1 = (byte)a.Key1,
                    Key2 = (byte)a.Key2,
                    Mode = (byte)a.Mode,
                    Label1 = c1 != null ? c1.Label : HidKeyCatalog.GetKeyboardShort((byte)a.Key1),
                    Label2 = c2 != null ? c2.Label : HidKeyCatalog.GetKeyboardShort((byte)a.Key2)
                });
            }
            return pairs;
        }

        public List<SocdSlotEntry> ExtractSocdSlots()
        {
            var found = new List<SocdSlotEntry>();
            for (int i = 0; i < 128; i++)
            {
                int off = i * 4;
                if (Raw512[off] == 0x0B)
                {
                    found.Add(new SocdSlotEntry
                    {
                        Slot = i,
                        Mode = Raw512[off + 1],
                        Key1 = Raw512[off + 2],
                        Key2 = Raw512[off + 3]
                    });
                }
            }
            return found;
        }

        public byte[] ToBytes()
        {
            return (byte[])Raw512.Clone();
        }
    }
}
