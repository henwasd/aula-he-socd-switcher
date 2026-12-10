using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AulaSocdSwitcher
{
    public static class HidTransport
    {
        public const byte CMD_GET_DEVICE_INFO = 0x10;
        public const byte CMD_GET_GAME_MODE = 0x11;
        public const byte CMD_GET_KEY = 0x12;
        public const byte CMD_GET_LED_EFFECT = 0x13;
        public const byte CMD_GET_CUSTOM_LED = 0x14;
        public const byte CMD_GET_MACRO = 0x15;
        public const byte CMD_GET_FN_KEY = 0x16;
        public const byte CMD_GET_MAGNETIC_RT = 0x17;
        public const byte CMD_GET_DKS = 0x18;

        public const byte CMD_SET_GAME_MODE = 0x21;
        public const byte CMD_SET_KEY = 0x22;
        public const byte CMD_SET_LED_EFFECT = 0x23;
        public const byte CMD_SET_CUSTOM_LED = 0x24;
        public const byte CMD_SET_MACRO = 0x25;
        public const byte CMD_SET_FN_KEY = 0x26;
        public const byte CMD_SET_MAGNETIC_RT = 0x27;
        public const byte CMD_SET_DKS = 0x28;

        // Streaming RAM somente USB cabeado (65B)
        public const byte CMD_STREAM_LED_USB = 0x32;
        public const byte CMD_CLEAR_LED_STREAM = 0x36;

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        private const int ERROR_IO_PENDING = 997;
        private const uint WAIT_OBJECT_0 = 0x00000000;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DeviceInterfaceDetailData, uint DeviceInterfaceDetailDataSize, out uint RequiredSize, IntPtr DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(IntPtr hFile, ref NativeOverlapped lpOverlapped, out uint lpNumberOfBytesTransferred, bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(IntPtr hFile, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ResetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetAttributes(IntPtr HidDeviceObject, ref HIDD_ATTRIBUTES Attributes);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetPreparsedData(IntPtr HidDeviceObject, out IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern int HidP_GetCaps(IntPtr PreparsedData, out HIDP_CAPS Capabilities);

        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool HidD_GetProductString(IntPtr HidDeviceObject, StringBuilder Buffer, uint BufferLength);

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDD_ATTRIBUTES
        {
            public uint Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        public static List<HidInterfaceInfo> EnumerateAll()
        {
            var list = new List<HidInterfaceInfo>();
            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);
            IntPtr devInfo = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (devInfo == INVALID_HANDLE_VALUE) return list;

            try
            {
                var ifData = new SP_DEVICE_INTERFACE_DATA();
                ifData.cbSize = (uint)Marshal.SizeOf(ifData);

                for (uint i = 0; SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref hidGuid, i, ref ifData); i++)
                {
                    uint reqSize = 0;
                    SetupDiGetDeviceInterfaceDetail(devInfo, ref ifData, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                    if (reqSize == 0) continue;

                    IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(devInfo, ref ifData, detailBuf, reqSize, out reqSize, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringAuto(IntPtr.Add(detailBuf, 4));
                        IntPtr h = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                        if (h == INVALID_HANDLE_VALUE) continue;

                        try
                        {
                            var attr = new HIDD_ATTRIBUTES { Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES)) };
                            if (!HidD_GetAttributes(h, ref attr)) continue;

                            IntPtr pp;
                            var caps = new HIDP_CAPS();
                            if (HidD_GetPreparsedData(h, out pp))
                            {
                                HidP_GetCaps(pp, out caps);
                                HidD_FreePreparsedData(pp);
                            }

                            var prod = new StringBuilder(256);
                            HidD_GetProductString(h, prod, 256);

                            list.Add(new HidInterfaceInfo
                            {
                                VendorId = attr.VendorID,
                                ProductId = attr.ProductID,
                                VersionNumber = attr.VersionNumber,
                                Product = prod.ToString(),
                                UsagePage = caps.UsagePage,
                                Usage = caps.Usage,
                                InputReportLength = caps.InputReportByteLength,
                                OutputReportLength = caps.OutputReportByteLength,
                                FeatureReportLength = caps.FeatureReportByteLength,
                                DevicePath = path
                            });
                        }
                        finally
                        {
                            CloseHandle(h);
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
            return list;
        }

        public static List<HidInterfaceInfo> FindSupportedDevices(AppConfig cfg)
        {
            var all = EnumerateAll();
            var matched = new List<HidInterfaceInfo>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var f in cfg.Devices)
            {
                int vid = AppConfig.ParseHexOrWildcard(f.Vid);
                int pid = AppConfig.ParseHexOrWildcard(f.Pid);
                int up = AppConfig.ParseHexOrWildcard(f.UsagePage);
                int u = AppConfig.ParseHexOrWildcard(f.Usage);

                foreach (var d in all)
                {
                    if (seenPaths.Contains(d.DevicePath)) continue;
                    if (vid >= 0 && d.VendorId != vid) continue;
                    if (pid >= 0 && d.ProductId != pid) continue;
                    if (up >= 0 && d.UsagePage != up) continue;
                    if (u >= 0 && d.Usage != u) continue;
                    if (d.InputReportLength < 33 || d.OutputReportLength < 33) continue;

                    d.MatchedLabel = string.IsNullOrEmpty(d.Product)
                        ? f.Label
                        : string.Format("{0} (0x{1:X4}:0x{2:X4} / 0x{3:X4})", d.Product, d.VendorId, d.ProductId, d.UsagePage);
                    seenPaths.Add(d.DevicePath);
                    matched.Add(d);
                }
            }
            return matched;
        }

        public static HidInterfaceInfo FindPrimaryDevice(AppConfig cfg)
        {
            var list = FindSupportedDevices(cfg);
            if (list.Count == 0)
                throw new Exception("Nenhum teclado AULA/SONiX HE suportado encontrado (2.4GHz ou USB).");
            return list[0];
        }

        private static byte[] ExchangeChunk(IntPtr h, int reportLen, byte[] outBuf, byte expectedCmd, int expectedAddr, int timeoutMs)
        {
            byte[] inBuf = new byte[reportLen];
            IntPtr evR = CreateEvent(IntPtr.Zero, true, false, null);
            IntPtr evW = CreateEvent(IntPtr.Zero, true, false, null);
            try
            {
                ResetEvent(evR);
                var ovR = new NativeOverlapped { EventHandle = evR };
                uint readBytes = 0;
                bool rOk = ReadFile(h, inBuf, (uint)inBuf.Length, out readBytes, ref ovR);
                int rErr = rOk ? 0 : Marshal.GetLastWin32Error();

                ResetEvent(evW);
                var ovW = new NativeOverlapped { EventHandle = evW };
                uint written = 0;
                bool wOk = WriteFile(h, outBuf, (uint)outBuf.Length, out written, ref ovW);
                int wErr = wOk ? 0 : Marshal.GetLastWin32Error();
                if (!wOk && wErr == ERROR_IO_PENDING)
                {
                    if (WaitForSingleObject(evW, (uint)timeoutMs) == WAIT_OBJECT_0)
                        wOk = GetOverlappedResult(h, ref ovW, out written, false);
                    else
                    {
                        CancelIoEx(h, IntPtr.Zero);
                        return null;
                    }
                }
                if (!wOk)
                {
                    CancelIoEx(h, IntPtr.Zero);
                    return null;
                }

                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < timeoutMs)
                {
                    int remaining = Math.Max(50, timeoutMs - (int)sw.ElapsedMilliseconds);
                    if (!rOk && rErr == ERROR_IO_PENDING)
                    {
                        if (WaitForSingleObject(evR, (uint)remaining) == WAIT_OBJECT_0)
                        {
                            rOk = GetOverlappedResult(h, ref ovR, out readBytes, false);
                            rErr = rOk ? 0 : Marshal.GetLastWin32Error();
                        }
                        else
                        {
                            CancelIoEx(h, IntPtr.Zero);
                            return null;
                        }
                    }
                    if (rOk && readBytes >= 10 && inBuf[1] == 0x55 && inBuf[2] == expectedCmd)
                    {
                        int respAddr = inBuf[4] | (inBuf[5] << 8);
                        if (expectedAddr < 0 || respAddr == expectedAddr)
                        {
                            byte[] payload = new byte[reportLen - 1];
                            Array.Copy(inBuf, 1, payload, 0, Math.Min(payload.Length, (int)readBytes - 1));
                            return payload;
                        }
                    }
                    Array.Clear(inBuf, 0, inBuf.Length);
                    ResetEvent(evR);
                    ovR = new NativeOverlapped { EventHandle = evR };
                    rOk = ReadFile(h, inBuf, (uint)inBuf.Length, out readBytes, ref ovR);
                    rErr = rOk ? 0 : Marshal.GetLastWin32Error();
                }
                CancelIoEx(h, IntPtr.Zero);
                return null;
            }
            finally
            {
                if (evR != IntPtr.Zero) CloseHandle(evR);
                if (evW != IntPtr.Zero) CloseHandle(evW);
            }
        }

        public static byte[] TransferBlock(HidInterfaceInfo dev, byte cmd, int contentSize, byte[] writeData, int timeoutMs = 1200, int maxRetries = 1, int chunkDelayMs = 25)
        {
            int reportLen = dev.OutputReportLength;
            int payloadSize = reportLen - 1;
            int chunkSize = payloadSize - 8;
            int totalChunks = (int)Math.Ceiling((double)contentSize / chunkSize);
            byte[] readResult = (writeData == null) ? new byte[contentSize] : null;

            IntPtr h = CreateFile(dev.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (h == INVALID_HANDLE_VALUE)
                throw new Exception("CreateFile falhou (Win32Error=" + Marshal.GetLastWin32Error() + ")");

            try
            {
                for (int m = 0; m < totalChunks; m++)
                {
                    int addr = m * chunkSize;
                    int len = (m == totalChunks - 1) ? (contentSize - addr) : chunkSize;
                    bool isLast = (m == totalChunks - 1);

                    byte[] outBuf = new byte[reportLen];
                    outBuf[0] = 0x00;
                    outBuf[1] = 0xAA;
                    outBuf[2] = cmd;
                    outBuf[3] = (byte)len;
                    outBuf[4] = (byte)(addr & 0xFF);
                    outBuf[5] = (byte)((addr >> 8) & 0xFF);
                    outBuf[6] = 0x00;
                    outBuf[7] = (byte)(isLast ? 1 : 0);
                    outBuf[8] = 0x00;

                    if (writeData != null)
                    {
                        int copyLen = Math.Min(len, writeData.Length - addr);
                        if (copyLen > 0) Array.Copy(writeData, addr, outBuf, 9, copyLen);
                    }

                    int chunkTimeout = (writeData != null && isLast) ? Math.Max(timeoutMs, 2500) : timeoutMs;
                    byte[] resp = null;
                    for (int attempt = 0; attempt <= maxRetries && resp == null; attempt++)
                    {
                        resp = ExchangeChunk(h, reportLen, outBuf, cmd, addr, chunkTimeout);
                        if (resp == null && attempt < maxRetries) Thread.Sleep(80);
                    }
                    if (resp == null)
                        throw new Exception(string.Format("Timeout no comando 0x{0:X2} (chunk {1}/{2}, addr={3}) - teclado pode estar em modo sleep.", cmd, m + 1, totalChunks, addr));

                    if (readResult != null)
                        Array.Copy(resp, 8, readResult, addr, Math.Min(len, resp.Length - 8));

                    if (m < totalChunks - 1 && chunkDelayMs > 0)
                        Thread.Sleep(chunkDelayMs);
                }
                return readResult;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        // Envia 1 frame RGB em RAM (SOMENTE USB cabeado >= 65B via CMD_STREAM_LED_USB = 0x32)
        public static bool SendUsbLiveRgbFrame(IntPtr handle, int reportLen, byte[] rgb512, int[] sortedSlots)
        {
            if (!IsValidHandle(handle) || reportLen < 65 || rgb512 == null || rgb512.Length < 512 || sortedSlots == null || sortedSlots.Length == 0)
                return false;

            int payloadLen = reportLen - 1;
            int totalBytes = sortedSlots.Length * 4;
            byte[] packed = new byte[totalBytes];
            for (int i = 0; i < sortedSlots.Length; i++)
            {
                int slot = sortedSlots[i];
                packed[i * 4] = (byte)slot;
                packed[i * 4 + 1] = rgb512[slot * 4 + 1];
                packed[i * 4 + 2] = rgb512[slot * 4 + 2];
                packed[i * 4 + 3] = rgb512[slot * 4 + 3];
            }

            int chunkSize = Math.Min(56, ((payloadLen - 8) / 4) * 4);
            int totalChunks = (int)Math.Ceiling((double)totalBytes / chunkSize);
            for (int m = 0; m < totalChunks; m++)
            {
                int addr = m * chunkSize;
                int len = Math.Min(chunkSize, totalBytes - addr);
                byte[] outBuf = new byte[reportLen];
                outBuf[0] = 0x00;
                outBuf[1] = 0xAA;
                outBuf[2] = CMD_STREAM_LED_USB;
                outBuf[3] = (byte)len;
                outBuf[4] = (byte)(addr & 0xFF);
                outBuf[5] = (byte)((addr >> 8) & 0xFF);
                outBuf[6] = 0x00;
                outBuf[7] = (byte)((m == totalChunks - 1) ? 1 : 0);
                outBuf[8] = 0x00;
                Array.Copy(packed, addr, outBuf, 9, len);
                if (!WriteRawOverlapped(handle, outBuf, 150)) return false;
                if (m < totalChunks - 1) Thread.Sleep(2);
            }
            return true;
        }

        public static IntPtr OpenStreamHandle(HidInterfaceInfo dev)
        {
            return CreateFile(dev.DevicePath, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        }

        public static void CloseStreamHandle(IntPtr handle)
        {
            if (handle != IntPtr.Zero && handle != INVALID_HANDLE_VALUE)
                CloseHandle(handle);
        }

        public static bool IsValidHandle(IntPtr handle)
        {
            return handle != IntPtr.Zero && handle != INVALID_HANDLE_VALUE;
        }

        public static void ClearLiveRgbStream(HidInterfaceInfo dev)
        {
            // No dongle 2.4GHz (<65B) nunca enviamos comandos de stream (evita apagar LEDs no fw 1.53)
            if (dev == null || dev.OutputReportLength < 65) return;
            try
            {
                IntPtr h = OpenStreamHandle(dev);
                if (!IsValidHandle(h)) return;
                try
                {
                    byte[] outBuf = new byte[dev.OutputReportLength];
                    outBuf[0] = 0x00;
                    outBuf[1] = 0xAA;
                    outBuf[2] = CMD_CLEAR_LED_STREAM;
                    outBuf[7] = 0x01;
                    WriteRawOverlapped(h, outBuf, 250);
                    Thread.Sleep(25);
                }
                finally { CloseHandle(h); }
            }
            catch { }
        }

        private static bool WriteRawOverlapped(IntPtr h, byte[] outBuf, int timeoutMs)
        {
            IntPtr evW = CreateEvent(IntPtr.Zero, true, false, null);
            try
            {
                ResetEvent(evW);
                var ovW = new NativeOverlapped { EventHandle = evW };
                uint written = 0;
                bool wOk = WriteFile(h, outBuf, (uint)outBuf.Length, out written, ref ovW);
                int wErr = wOk ? 0 : Marshal.GetLastWin32Error();
                if (!wOk && wErr == ERROR_IO_PENDING)
                {
                    if (WaitForSingleObject(evW, (uint)timeoutMs) == WAIT_OBJECT_0)
                        wOk = GetOverlappedResult(h, ref ovW, out written, false);
                    else
                    {
                        CancelIoEx(h, IntPtr.Zero);
                        return false;
                    }
                }
                return wOk;
            }
            finally
            {
                if (evW != IntPtr.Zero) CloseHandle(evW);
            }
        }
    }
}
