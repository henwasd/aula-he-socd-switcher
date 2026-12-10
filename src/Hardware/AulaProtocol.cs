using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace AulaSocdSwitcher
{
    public class CapturedHardwareBlocks
    {
        public string Connection { get; set; }
        public byte[] LedEffect16 { get; set; }
        public byte[] GameMode56 { get; set; }
        public byte[] KeyMatrix512 { get; set; }
        public byte[] CustomLed512 { get; set; }
        public byte[] FnMatrix512 { get; set; }
        public byte[] MagneticRt1024 { get; set; }
    }

    public static class AulaProtocol
    {
        public static DeviceInfo GetDeviceInfo(HidInterfaceInfo dev, int chunkDelayMs)
        {
            byte[] t = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_DEVICE_INFO, 56, null, 1200, 1, chunkDelayMs);
            ushort vid = (ushort)(t[4] | (t[5] << 8));
            ushort pid = (ushort)(t[6] | (t[7] << 8));
            double ver = ((t[8] & 0x0F) + (((t[8] & 0xF0) >> 4) * 10) + (t[9] * 100)) / 100.0;
            return new DeviceInfo
            {
                ConnectionLabel = dev.MatchedLabel,
                Product = dev.Product,
                VendorId = vid,
                ProductId = pid,
                FirmwareVersion = ver.ToString("F2", CultureInfo.InvariantCulture),
                WorkMode = t[16],
                BatteryPercent = t[17],
                Charging = t[18] != 0
            };
        }

        public static void ReadLedData(HidInterfaceInfo dev, int chunkDelayMs, out byte[] ledEffect, out byte[] customLed)
        {
            ledEffect = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_LED_EFFECT, 16, null, 1200, 1, chunkDelayMs);
            Thread.Sleep(220);
            customLed = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_CUSTOM_LED, 512, null, 1200, 1, chunkDelayMs);
        }

        public static CapturedHardwareBlocks ReadFullProfileBlocks(HidInterfaceInfo dev, int chunkDelayMs, bool includeRt)
        {
            byte[] ledBytes = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_LED_EFFECT, 16, null, 1200, 1, chunkDelayMs);
            Thread.Sleep(220);
            byte[] gameBytes = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_GAME_MODE, 56, null, 1200, 1, chunkDelayMs);
            Thread.Sleep(220);
            byte[] keyBytes = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_KEY, 512, null, 1200, 1, chunkDelayMs);
            Thread.Sleep(300);
            byte[] customLed = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_CUSTOM_LED, 512, null, 1200, 1, chunkDelayMs);
            Thread.Sleep(240);
            byte[] fnBytes = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_FN_KEY, 512, null, 1200, 1, chunkDelayMs);

            byte[] rtBytes = null;
            if (includeRt)
            {
                Thread.Sleep(300);
                rtBytes = HidTransport.TransferBlock(dev, HidTransport.CMD_GET_MAGNETIC_RT, 1024, null, 1500, 1, chunkDelayMs);
            }

            return new CapturedHardwareBlocks
            {
                Connection = dev.MatchedLabel,
                LedEffect16 = ledBytes,
                GameMode56 = gameBytes,
                KeyMatrix512 = keyBytes,
                CustomLed512 = customLed,
                FnMatrix512 = fnBytes,
                MagneticRt1024 = rtBytes
            };
        }

        public static byte[] ReadKeyMatrix(HidInterfaceInfo dev, int chunkDelayMs)
        {
            return HidTransport.TransferBlock(dev, HidTransport.CMD_GET_KEY, 512, null, 1200, 1, chunkDelayMs);
        }

        public static byte[] ReadFnMatrix(HidInterfaceInfo dev, int chunkDelayMs)
        {
            return HidTransport.TransferBlock(dev, HidTransport.CMD_GET_FN_KEY, 512, null, 1200, 1, chunkDelayMs);
        }

        public static void WriteKeyMatrix(HidInterfaceInfo dev, byte[] keyMatrix512, int chunkDelayMs)
        {
            HidTransport.TransferBlock(dev, HidTransport.CMD_SET_KEY, 512, keyMatrix512, 1200, 1, chunkDelayMs);
            Thread.Sleep(240);
        }

        public static void WriteFnMatrix(HidInterfaceInfo dev, byte[] fnMatrix512, int chunkDelayMs)
        {
            HidTransport.TransferBlock(dev, HidTransport.CMD_SET_FN_KEY, 512, fnMatrix512, 1200, 1, chunkDelayMs);
            Thread.Sleep(240);
        }

        public static void WriteLedConfig(HidInterfaceInfo dev, byte[] ledEffect16, byte[] customLed512, int chunkDelayMs)
        {
            byte[] ledCopy = (ledEffect16 != null && ledEffect16.Length >= 16) ? (byte[])ledEffect16.Clone() : new byte[16];
            ledCopy[4] = 0xFF;
            ledCopy[14] = 0xAA;
            ledCopy[15] = 0x55;

            if (ledCopy[0] == 20 && customLed512 != null && customLed512.Length >= 512)
            {
                HidTransport.TransferBlock(dev, HidTransport.CMD_SET_CUSTOM_LED, 512, customLed512, 1200, 1, chunkDelayMs);
                // Obrigatorio aguardar commit da flash antes de enviar 0x23 no dongle 2.4GHz
                Thread.Sleep(300);
            }

            HidTransport.TransferBlock(dev, HidTransport.CMD_SET_LED_EFFECT, 16, ledCopy, 1200, 1, chunkDelayMs);
            Thread.Sleep(200);
        }

        public static byte[] ReadGameMode(HidInterfaceInfo dev, int chunkDelayMs)
        {
            return HidTransport.TransferBlock(dev, HidTransport.CMD_GET_GAME_MODE, 56, null, 1200, 1, chunkDelayMs);
        }

        public static byte[] ReadMagneticRt(HidInterfaceInfo dev, int chunkDelayMs)
        {
            return HidTransport.TransferBlock(dev, HidTransport.CMD_GET_MAGNETIC_RT, 1024, null, 1500, 1, chunkDelayMs);
        }

        public static void WriteGameMode(HidInterfaceInfo dev, byte[] gameMode56, int chunkDelayMs)
        {
            HidTransport.TransferBlock(dev, HidTransport.CMD_SET_GAME_MODE, 56, gameMode56, 1200, 1, chunkDelayMs);
            Thread.Sleep(180);
        }

        public static void WriteMagneticRt(HidInterfaceInfo dev, byte[] rt1024, int chunkDelayMs)
        {
            HidTransport.TransferBlock(dev, HidTransport.CMD_SET_MAGNETIC_RT, 1024, rt1024, 1500, 1, chunkDelayMs);
            Thread.Sleep(240);
        }

        public static List<SocdSlotEntry> ScanSocdSlots(byte[] keyMatrix512)
        {
            var found = new List<SocdSlotEntry>();
            if (keyMatrix512 == null || keyMatrix512.Length < 512) return found;
            for (int i = 0; i < 128; i++)
            {
                int off = i * 4;
                if (keyMatrix512[off] == 0x0B)
                {
                    found.Add(new SocdSlotEntry
                    {
                        Slot = i,
                        Mode = keyMatrix512[off + 1],
                        Key1 = keyMatrix512[off + 2],
                        Key2 = keyMatrix512[off + 3]
                    });
                }
            }
            return found;
        }
    }
}
