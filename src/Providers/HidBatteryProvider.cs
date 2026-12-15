using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.Providers
{
    /// <summary>
    /// Queries supported wireless peripherals directly over HID:
    /// - Logitech HID++ 2.0 (Lightspeed, Unifying, Bolt, USB/Wireless mice, keyboards, headsets)
    /// - Sony DualSense / DualSense Edge / DualShock 4
    /// </summary>
    public class HidBatteryProvider : IBatteryProvider
    {
        public string ProviderName { get { return "HID Direct"; } }

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        private const uint WAIT_OBJECT_0 = 0x00000000;

        private const ushort VID_SONY = 0x054C;
        private const ushort PID_DUALSHOCK4_V1 = 0x05C4;
        private const ushort PID_DUALSHOCK4_V2 = 0x09CC;
        private const ushort PID_DUALSENSE = 0x0CE6;
        private const ushort PID_DUALSENSE_EDGE = 0x0DF2;

        private const ushort VID_LOGITECH = 0x046D;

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

        [StructLayout(LayoutKind.Sequential)]
        private struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("hid.dll")]
        private static extern void HidD_GetHidGuid(out Guid HidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetAttributes(IntPtr HidDeviceObject, ref HIDD_ATTRIBUTES Attributes);

        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool HidD_GetProductString(IntPtr HidDeviceObject, byte[] Buffer, uint BufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetInputReport(IntPtr HidDeviceObject, byte[] ReportBuffer, uint ReportBufferLength);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_GetPreparsedData(IntPtr HidDeviceObject, out IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        private static extern int HidP_GetCaps(IntPtr PreparsedData, out HIDP_CAPS Capabilities);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(
            ref Guid ClassGuid,
            string Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr DeviceInfoSet,
            IntPtr DeviceInfoData,
            ref Guid InterfaceClassGuid,
            uint MemberIndex,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr DeviceInfoSet,
            ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
            IntPtr DeviceInterfaceDetailData,
            uint DeviceInterfaceDetailDataSize,
            out uint RequiredSize,
            IntPtr DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFile(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten,
            ref OVERLAPPED lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(
            IntPtr hFile,
            byte[] lpBuffer,
            uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead,
            ref OVERLAPPED lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetOverlappedResult(
            IntPtr hFile,
            ref OVERLAPPED lpOverlapped,
            out uint lpNumberOfBytesTransferred,
            bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CancelIoEx(IntPtr hFile, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        public List<DeviceBatteryInfo> GetDevices()
        {
            var results = new List<DeviceBatteryInfo>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var log = new StringBuilder();
            log.AppendLine("=== HID Scan " + DateTime.Now.ToString("HH:mm:ss") + " ===");

            Guid hidGuid;
            HidD_GetHidGuid(out hidGuid);

            IntPtr devInfoSet = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (devInfoSet == IntPtr.Zero || devInfoSet.ToInt64() == -1)
                return results;

            try
            {
                SP_DEVICE_INTERFACE_DATA ifData = new SP_DEVICE_INTERFACE_DATA();
                ifData.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));

                uint index = 0;
                while (SetupDiEnumDeviceInterfaces(devInfoSet, IntPtr.Zero, ref hidGuid, index++, ref ifData))
                {
                    string path = GetDevicePath(devInfoSet, ref ifData);
                    if (string.IsNullOrEmpty(path))
                        continue;

                    bool isLogiPath = path.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) >= 0;

                    IntPtr handle = CreateFile(
                        path,
                        GENERIC_READ | GENERIC_WRITE,
                        FILE_SHARE_READ | FILE_SHARE_WRITE,
                        IntPtr.Zero,
                        OPEN_EXISTING,
                        FILE_FLAG_OVERLAPPED,
                        IntPtr.Zero);

                    if (handle == IntPtr.Zero || handle.ToInt64() == -1)
                    {
                        if (isLogiPath)
                            log.AppendLine("CreateFile(RW) failed err=" + Marshal.GetLastWin32Error() + " path=" + path);
                        continue;
                    }

                    try
                    {
                        HIDD_ATTRIBUTES attrs = new HIDD_ATTRIBUTES();
                        attrs.Size = (uint)Marshal.SizeOf(typeof(HIDD_ATTRIBUTES));
                        if (!HidD_GetAttributes(handle, ref attrs))
                            continue;

                        if (attrs.VendorID == VID_SONY)
                        {
                            string key = string.Format("SONY_{0:X4}_{1:X4}", attrs.VendorID, attrs.ProductID);
                            if (!seenKeys.Contains(key))
                            {
                                DeviceBatteryInfo sonyInfo = TryReadSonyController(handle, attrs.ProductID, key);
                                if (sonyInfo != null)
                                {
                                    seenKeys.Add(key);
                                    results.Add(sonyInfo);
                                }
                            }
                        }
                        else if (attrs.VendorID == VID_LOGITECH)
                        {
                            TryReadLogitechHidPlusPlus(handle, attrs.ProductID, seenKeys, results, log);
                        }
                    }
                    finally
                    {
                        CloseHandle(handle);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfoSet);
                WriteDebugLog(log.ToString());
            }

            return results;
        }

        private static void WriteDebugLog(string content)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TrayBatt");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hid_debug.log"), content);
            }
            catch
            {
            }
        }

        private static void TryReadLogitechHidPlusPlus(
            IntPtr handle,
            ushort pid,
            HashSet<string> seenKeys,
            List<DeviceBatteryInfo> results,
            StringBuilder log)
        {
            IntPtr preparsed;
            if (!HidD_GetPreparsedData(handle, out preparsed))
                return;

            HIDP_CAPS caps;
            int capsRes;
            try
            {
                capsRes = HidP_GetCaps(preparsed, out caps);
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }

            if (capsRes <= 0)
                return;

            log.AppendFormat("Logi PID={0:X4} UP={1:X4} U={2:X4} In={3} Out={4}\r\n",
                pid, caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength);

            // HID++ uses Vendor-defined UsagePage 0xFF00 (mice/keyboards) or 0xFF43 (Logitech G headsets)
            if (caps.UsagePage != 0xFF00 && caps.UsagePage != 0xFF43)
                return;

            byte reportId;
            int outLen = caps.OutputReportByteLength;
            int inLen = caps.InputReportByteLength;
            if (outLen == 20 && inLen >= 20)
                reportId = 0x11;
            else if (outLen == 7 && inLen >= 7)
                reportId = 0x10;
            else
                return;

            string productFallback = GetProductString(handle);
            // Probe receiver slots (1..6) and direct device (0xFF)
            byte[] indicesToProbe = new byte[] { 1, 2, 3, 4, 5, 6, 0xFF };

            foreach (byte devIdx in indicesToProbe)
            {
                int percent;
                bool isCharging;
                if (!TryQueryLogitechBattery(handle, reportId, outLen, inLen, devIdx, out percent, out isCharging, log))
                    continue;

                DeviceCategory? logiCategory;
                string devName = TryQueryLogitechNameAndType(handle, reportId, outLen, inLen, devIdx, out logiCategory);
                if (string.IsNullOrWhiteSpace(devName))
                    devName = !string.IsNullOrWhiteSpace(productFallback) ? productFallback : "Logitech Wireless Device";

                DeviceCategory category = logiCategory ?? PnpBatteryProvider.InferCategory(devName, "");
                if (category == DeviceCategory.Mouse &&
                    string.Equals(devName, "PRO X Wireless", StringComparison.OrdinalIgnoreCase))
                {
                    devName = "PRO X Superlight";
                }

                string key = string.Format("LOGI_{0:X4}_{1}_{2}", pid, devIdx, devName);
                if (seenKeys.Contains(key))
                    continue;

                seenKeys.Add(key);
                results.Add(new DeviceBatteryInfo
                {
                    Id = key,
                    Name = devName,
                    Category = category,
                    BatteryPercent = percent,
                    IsCharging = isCharging,
                    Source = "HID++ (Logitech)",
                    IsConnected = true,
                    LastUpdated = DateTime.Now
                });
            }
        }

        private enum HidQueryStatus
        {
            Ok,
            FeatureNotSupported,
            DeviceOfflineOrTimeout
        }

        private static bool TryQueryLogitechBattery(
            IntPtr handle,
            byte reportId,
            int outLen,
            int inLen,
            byte devIdx,
            out int percent,
            out bool isCharging,
            StringBuilder log)
        {
            percent = 0;
            isCharging = false;

            // 1. Try Feature 0x1004 (Unified Battery)
            HidQueryStatus status1004;
            byte feat1004 = GetLogitechFeatureIndex(handle, reportId, outLen, inLen, devIdx, 0x10, 0x04, log, out status1004);
            if (status1004 == HidQueryStatus.DeviceOfflineOrTimeout)
                return false;

            if (feat1004 != 0)
            {
                byte[] resp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat1004, 0x1A, 0x00, 0x00, log);
                if (resp != null && resp.Length >= 7)
                {
                    int soc = resp[4];
                    byte status = resp[6];
                    log.AppendFormat("  devIdx={0} 0x1004 soc={1} status={2}\r\n", devIdx, soc, status);
                    if (soc >= 0 && soc <= 100)
                    {
                        percent = soc;
                        isCharging = (status == 1 || status == 2 || status == 3 || status == 4);
                        return true;
                    }
                }
            }

            // 2. Try Feature 0x1000 (Battery Level Status)
            HidQueryStatus status1000;
            byte feat1000 = GetLogitechFeatureIndex(handle, reportId, outLen, inLen, devIdx, 0x10, 0x00, log, out status1000);
            if (status1000 == HidQueryStatus.DeviceOfflineOrTimeout)
                return false;

            if (feat1000 != 0)
            {
                byte[] resp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat1000, 0x0A, 0x00, 0x00, log);
                if (resp != null && resp.Length >= 7)
                {
                    int level = resp[4];
                    byte status = resp[6];
                    log.AppendFormat("  devIdx={0} 0x1000 level={1} status={2}\r\n", devIdx, level, status);
                    if (level >= 0 && level <= 100)
                    {
                        percent = level;
                        isCharging = (status == 1 || status == 2 || status == 3);
                        return true;
                    }
                }
            }

            // 3. Try Feature 0x1001 (Battery Voltage)
            HidQueryStatus status1001;
            byte feat1001 = GetLogitechFeatureIndex(handle, reportId, outLen, inLen, devIdx, 0x10, 0x01, log, out status1001);
            if (status1001 == HidQueryStatus.DeviceOfflineOrTimeout)
                return false;

            if (feat1001 != 0)
            {
                byte[] resp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat1001, 0x0A, 0x00, 0x00, log);
                if (resp != null && resp.Length >= 7)
                {
                    int mv = (resp[4] << 8) | resp[5];
                    byte flags = resp[6];
                    log.AppendFormat("  devIdx={0} 0x1001 mv={1} flags={2:X2}\r\n", devIdx, mv, flags);
                    if (mv >= 2500 && mv <= 5000)
                    {
                        percent = VoltageToPercent(mv);
                        isCharging = (flags & 0x80) != 0;
                        return true;
                    }
                }
            }

            // 4. Try Feature 0x1F20 (ADC Measurement - used by Logitech G headsets e.g. PRO X / G733)
            HidQueryStatus status1F20;
            byte feat1F20 = GetLogitechFeatureIndex(handle, reportId, outLen, inLen, devIdx, 0x1F, 0x20, log, out status1F20);
            if (feat1F20 != 0)
            {
                byte[] resp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat1F20, 0x0A, 0x00, 0x00, log);
                if (resp != null && resp.Length >= 7)
                {
                    int mv = (resp[4] << 8) | resp[5];
                    byte status = resp[6];
                    log.AppendFormat("  devIdx={0} 0x1F20 mv={1} status={2:X2}\r\n", devIdx, mv, status);
                    if (mv >= 2500 && mv <= 5000)
                    {
                        percent = VoltageToPercent(mv);
                        isCharging = (status == 0x03 || status == 0x07);
                        return true;
                    }
                }
            }

            return false;
        }

        private static int VoltageToPercent(int mv)
        {
            // Typical Li-Ion 1S curve (3400 mV = 0%, 4150 mV = 100%)
            if (mv <= 3400) return 0;
            if (mv >= 4150) return 100;
            return (int)Math.Round((mv - 3400) * 100.0 / (4150 - 3400));
        }

        private static byte GetLogitechFeatureIndex(
            IntPtr handle,
            byte reportId,
            int outLen,
            int inLen,
            byte devIdx,
            byte featHi,
            byte featLo,
            StringBuilder log,
            out HidQueryStatus queryStatus)
        {
            bool offlineOrTimeout;
            byte[] resp = SendHidPlusPlusEx(handle, reportId, outLen, inLen, devIdx, 0x00, 0x0A, featHi, featLo, log, out offlineOrTimeout);
            if (offlineOrTimeout)
            {
                queryStatus = HidQueryStatus.DeviceOfflineOrTimeout;
                return 0;
            }
            if (resp != null && resp.Length >= 5 && resp[4] != 0)
            {
                queryStatus = HidQueryStatus.Ok;
                return resp[4];
            }
            queryStatus = HidQueryStatus.FeatureNotSupported;
            return 0;
        }

        private static string TryQueryLogitechNameAndType(
            IntPtr handle,
            byte reportId,
            int outLen,
            int inLen,
            byte devIdx,
            out DeviceCategory? category)
        {
            category = null;
            HidQueryStatus dummy;
            byte feat0005 = GetLogitechFeatureIndex(handle, reportId, outLen, inLen, devIdx, 0x00, 0x05, null, out dummy);
            if (feat0005 == 0)
                return null;

            // fn 2 = GetDeviceType (0=Keyboard, 3=Mouse, 8=Headset, 11/12=Gamepad)
            byte[] typeResp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat0005, 0x2A, 0x00, 0x00, null);
            if (typeResp != null && typeResp.Length >= 5)
            {
                switch (typeResp[4])
                {
                    case 0:
                    case 2:
                        category = DeviceCategory.Keyboard;
                        break;
                    case 3:
                    case 4:
                    case 5:
                        category = DeviceCategory.Mouse;
                        break;
                    case 8:
                    case 14:
                    case 15:
                        category = DeviceCategory.Headset;
                        break;
                    case 11:
                    case 12:
                        category = DeviceCategory.Controller;
                        break;
                }
            }

            byte[] countResp = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat0005, 0x0A, 0x00, 0x00, null);
            if (countResp == null || countResp.Length < 5)
                return null;

            int totalLen = Math.Min((int)countResp[4], 48);
            if (totalLen <= 0)
                return null;

            var sb = new StringBuilder();
            int offset = 0;
            while (sb.Length < totalLen && offset < totalLen)
            {
                byte[] chunk = SendHidPlusPlus(handle, reportId, outLen, inLen, devIdx, feat0005, 0x1A, (byte)offset, 0x00, null);
                if (chunk == null || chunk.Length < 5)
                    break;

                int added = 0;
                for (int i = 4; i < chunk.Length && sb.Length < totalLen; i++)
                {
                    if (chunk[i] == 0) break;
                    sb.Append((char)chunk[i]);
                    added++;
                }
                if (added == 0) break;
                offset += added;
            }

            return sb.ToString().Trim();
        }

        private static byte[] SendHidPlusPlus(
            IntPtr handle,
            byte reportId,
            int outLen,
            int inLen,
            byte devIdx,
            byte featureIdx,
            byte fnAndSwId,
            byte param0,
            byte param1,
            StringBuilder log)
        {
            bool dummy;
            return SendHidPlusPlusEx(handle, reportId, outLen, inLen, devIdx, featureIdx, fnAndSwId, param0, param1, log, out dummy);
        }

        private static byte[] SendHidPlusPlusEx(
            IntPtr handle,
            byte reportId,
            int outLen,
            int inLen,
            byte devIdx,
            byte featureIdx,
            byte fnAndSwId,
            byte param0,
            byte param1,
            StringBuilder log,
            out bool offlineOrTimeout)
        {
            offlineOrTimeout = false;
            byte[] outBuf = new byte[outLen];
            outBuf[0] = reportId;
            outBuf[1] = devIdx;
            outBuf[2] = featureIdx;
            outBuf[3] = fnAndSwId;
            if (outLen > 4) outBuf[4] = param0;
            if (outLen > 5) outBuf[5] = param1;

            if (!WriteOverlapped(handle, outBuf, 50))
            {
                offlineOrTimeout = true;
                if (log != null)
                    log.AppendFormat("  WriteOverlapped failed devIdx={0} rep={1:X2} err={2}\r\n", devIdx, reportId, Marshal.GetLastWin32Error());
                return null;
            }

            // Read up to 12 packets to skip unrelated mouse/keyboard HID++ notifications
            for (int attempt = 0; attempt < 12; attempt++)
            {
                byte[] inBuf = ReadOverlapped(handle, inLen, 50);
                if (inBuf == null || inBuf.Length < 5)
                {
                    offlineOrTimeout = true;
                    return null;
                }

                // Error response from HID++ (0xFF or 0x8F)
                if ((inBuf[2] == 0xFF || inBuf[2] == 0x8F) && inBuf[1] == devIdx)
                {
                    byte errCode = inBuf.Length > 5 ? inBuf[5] : inBuf[4];
                    if (log != null)
                        log.AppendFormat("  HID++ error devIdx={0} feat={1:X2} errCode={2:X2}\r\n", devIdx, inBuf[3], errCode);
                    // 0x0A = Resource/Device not connected or unknown; 0x08 = Unknown device
                    if (errCode == 0x0A || errCode == 0x08 || inBuf[4] == 0x0A || inBuf[4] == 0x08)
                        offlineOrTimeout = true;
                    return null;
                }

                if (inBuf[1] == devIdx && inBuf[2] == featureIdx && (inBuf[3] & 0x0F) == (fnAndSwId & 0x0F))
                    return inBuf;
            }

            offlineOrTimeout = true;
            return null;
        }

        private static bool WriteOverlapped(IntPtr handle, byte[] data, uint timeoutMs)
        {
            IntPtr evt = CreateEvent(IntPtr.Zero, true, false, null);
            if (evt == IntPtr.Zero) return false;
            try
            {
                var ov = new OVERLAPPED { hEvent = evt };
                uint written;
                if (WriteFile(handle, data, (uint)data.Length, out written, ref ov))
                    return true;

                int err = Marshal.GetLastWin32Error();
                if (err != 997) // ERROR_IO_PENDING
                    return false;

                if (WaitForSingleObject(evt, timeoutMs) != WAIT_OBJECT_0)
                {
                    CancelIoEx(handle, IntPtr.Zero);
                    return false;
                }

                return GetOverlappedResult(handle, ref ov, out written, false);
            }
            finally
            {
                CloseHandle(evt);
            }
        }

        private static byte[] ReadOverlapped(IntPtr handle, int length, uint timeoutMs)
        {
            IntPtr evt = CreateEvent(IntPtr.Zero, true, false, null);
            if (evt == IntPtr.Zero) return null;
            try
            {
                byte[] buf = new byte[length];
                var ov = new OVERLAPPED { hEvent = evt };
                uint read;
                if (ReadFile(handle, buf, (uint)length, out read, ref ov))
                    return buf;

                int err = Marshal.GetLastWin32Error();
                if (err != 997) // ERROR_IO_PENDING
                    return null;

                if (WaitForSingleObject(evt, timeoutMs) != WAIT_OBJECT_0)
                {
                    CancelIoEx(handle, IntPtr.Zero);
                    return null;
                }

                if (GetOverlappedResult(handle, ref ov, out read, false) && read > 0)
                    return buf;

                return null;
            }
            finally
            {
                CloseHandle(evt);
            }
        }

        private static string GetProductString(IntPtr handle)
        {
            byte[] buf = new byte[256];
            if (HidD_GetProductString(handle, buf, (uint)buf.Length))
                return Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim();
            return null;
        }

        private static DeviceBatteryInfo TryReadSonyController(IntPtr handle, ushort pid, string key)
        {
            if (pid == PID_DUALSENSE || pid == PID_DUALSENSE_EDGE)
            {
                byte[] report = new byte[78];
                report[0] = 0x01;
                if (HidD_GetInputReport(handle, report, 64))
                {
                    byte status = report[53];
                    int rawLevel = status & 0x0F;
                    int powerState = (status >> 4) & 0x0F;
                    bool charging = (powerState == 0x01 || powerState == 0x02);
                    int percent = Math.Min(100, Math.Max(0, rawLevel * 10 + 5));
                    if (powerState == 0x02) percent = 100;

                    return new DeviceBatteryInfo
                    {
                        Id = key,
                        Name = pid == PID_DUALSENSE_EDGE ? "DualSense Edge" : "DualSense Wireless Controller",
                        Category = DeviceCategory.Controller,
                        BatteryPercent = percent,
                        IsCharging = charging,
                        Source = "HID Direct",
                        IsConnected = true,
                        LastUpdated = DateTime.Now
                    };
                }
            }
            else if (pid == PID_DUALSHOCK4_V1 || pid == PID_DUALSHOCK4_V2)
            {
                byte[] report = new byte[64];
                report[0] = 0x01;
                if (HidD_GetInputReport(handle, report, 64))
                {
                    byte status = report[30];
                    bool cableConnected = (status & 0x10) != 0;
                    int rawLevel = status & 0x0F;
                    int percent = cableConnected
                        ? Math.Min(100, rawLevel * 10)
                        : Math.Min(100, rawLevel * 10 + 5);

                    return new DeviceBatteryInfo
                    {
                        Id = key,
                        Name = "DualShock 4 Controller",
                        Category = DeviceCategory.Controller,
                        BatteryPercent = percent,
                        IsCharging = cableConnected,
                        Source = "HID Direct",
                        IsConnected = true,
                        LastUpdated = DateTime.Now
                    };
                }
            }

            return null;
        }

        private static string GetDevicePath(IntPtr devInfoSet, ref SP_DEVICE_INTERFACE_DATA ifData)
        {
            uint reqSize;
            SetupDiGetDeviceInterfaceDetail(devInfoSet, ref ifData, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
            if (reqSize == 0 || reqSize > 4096)
                return null;

            IntPtr detailBuffer = Marshal.AllocHGlobal((int)reqSize);
            try
            {
                Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                if (SetupDiGetDeviceInterfaceDetail(devInfoSet, ref ifData, detailBuffer, reqSize, out reqSize, IntPtr.Zero))
                {
                    IntPtr pDevicePath = new IntPtr(detailBuffer.ToInt64() + 4);
                    return Marshal.PtrToStringUni(pDevicePath);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(detailBuffer);
            }

            return null;
        }
    }
}
