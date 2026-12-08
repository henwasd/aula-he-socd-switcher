using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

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

    public static class HidProtocol
    {
        public const byte CMD_GET_DEVICE_INFO = 0x10;
        public const byte CMD_GET_GAME_MODE = 0x11;
        public const byte CMD_GET_KEY = 0x12;
        public const byte CMD_GET_LED_EFFECT = 0x13;
        public const byte CMD_GET_CUSTOM_LED = 0x14;
        public const byte CMD_GET_MAGNETIC_RT = 0x17;

        public const byte CMD_SET_GAME_MODE = 0x21;
        public const byte CMD_SET_KEY = 0x22;
        public const byte CMD_SET_LED_EFFECT = 0x23;
        public const byte CMD_SET_CUSTOM_LED = 0x24;
        public const byte CMD_SET_MAGNETIC_RT = 0x27;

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

        public static DeviceInfo GetDeviceInfo(HidInterfaceInfo dev, int chunkDelayMs = 25)
        {
            byte[] t = TransferBlock(dev, CMD_GET_DEVICE_INFO, 56, null, 1200, 1, chunkDelayMs);
            ushort vid = (ushort)(t[4] | (t[5] << 8));
            ushort pid = (ushort)(t[6] | (t[7] << 8));
            double ver = ((t[8] & 0x0F) + (((t[8] & 0xF0) >> 4) * 10) + (t[9] * 100)) / 100.0;
            return new DeviceInfo
            {
                ConnectionLabel = dev.MatchedLabel,
                Product = dev.Product,
                VendorId = vid,
                ProductId = pid,
                FirmwareVersion = ver.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
                WorkMode = t[16],
                BatteryPercent = t[17],
                Charging = t[18] != 0
            };
        }
    }
}
