using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.Providers
{
    /// <summary>
    /// Reads battery levels exposed natively by Windows PnP / Bluetooth / BLE drivers
    /// via SetupAPI and Configuration Manager (DEVPKEY_Device_BatteryLevel).
    /// </summary>
    public class PnpBatteryProvider : IBatteryProvider
    {
        public string ProviderName { get { return "Bluetooth / PnP"; } }

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_ALLCLASSES = 0x00000004;
        private const uint SPDRP_DEVICEDESC = 0x00000000;
        private const uint SPDRP_FRIENDLYNAME = 0x0000000C;
        private const uint SPDRP_CLASS = 0x00000007;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        private static readonly DEVPROPKEY DEVPKEY_Device_BatteryLevel = new DEVPROPKEY
        {
            fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
            pid = 2
        };

        private static readonly DEVPROPKEY DEVPKEY_Device_FriendlyName = new DEVPROPKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        private static readonly DEVPROPKEY DEVPKEY_NAME = new DEVPROPKEY
        {
            fmtid = new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"),
            pid = 10
        };

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(
            IntPtr ClassGuid,
            string Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            out uint PropertyRegDataType,
            byte[] PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceInstanceId(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            StringBuilder DeviceInstanceId,
            int DeviceInstanceIdSize,
            out int RequiredSize);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_DevNode_PropertyW(
            uint dnDevInst,
            ref DEVPROPKEY PropertyKey,
            out uint PropertyType,
            byte[] PropertyBuffer,
            ref uint PropertyBufferSize,
            uint ulFlags);

        public List<DeviceBatteryInfo> GetDevices()
        {
            var results = new List<DeviceBatteryInfo>();
            IntPtr devInfoSet = SetupDiGetClassDevs(IntPtr.Zero, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (devInfoSet == IntPtr.Zero || devInfoSet.ToInt64() == -1)
                return results;

            try
            {
                SP_DEVINFO_DATA devInfo = new SP_DEVINFO_DATA();
                devInfo.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

                uint index = 0;
                while (SetupDiEnumDeviceInfo(devInfoSet, index++, ref devInfo))
                {
                    int battery = GetBatteryLevel(devInfo.DevInst);
                    if (battery < 0 || battery > 100)
                        continue;

                    string instanceId = GetInstanceId(devInfoSet, ref devInfo);
                    // Skip internal ACPI system batteries (e.g. laptop main battery) if desired,
                    // or keep only wireless/Bluetooth/HID peripherals.
                    if (!string.IsNullOrEmpty(instanceId) &&
                        instanceId.StartsWith("ACPI\\", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string name = GetDevNodeString(devInfo.DevInst, DEVPKEY_Device_FriendlyName);
                    if (string.IsNullOrWhiteSpace(name))
                        name = GetRegistryString(devInfoSet, ref devInfo, SPDRP_FRIENDLYNAME);
                    if (string.IsNullOrWhiteSpace(name))
                        name = GetDevNodeString(devInfo.DevInst, DEVPKEY_NAME);
                    if (string.IsNullOrWhiteSpace(name))
                        name = GetRegistryString(devInfoSet, ref devInfo, SPDRP_DEVICEDESC);
                    if (string.IsNullOrWhiteSpace(name))
                        name = "Wireless Device";

                    string devClass = GetRegistryString(devInfoSet, ref devInfo, SPDRP_CLASS);

                    results.Add(new DeviceBatteryInfo
                    {
                        Id = !string.IsNullOrEmpty(instanceId) ? instanceId : name,
                        Name = CleanDeviceName(name),
                        Category = InferCategory(name, devClass),
                        BatteryPercent = battery,
                        IsCharging = false,
                        Source = ProviderName,
                        IsConnected = true,
                        LastUpdated = DateTime.Now
                    });
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfoSet);
            }

            return results;
        }

        private static int GetBatteryLevel(uint devInst)
        {
            uint propType;
            byte[] buffer = new byte[4];
            uint size = (uint)buffer.Length;
            DEVPROPKEY key = DEVPKEY_Device_BatteryLevel;
            uint cr = CM_Get_DevNode_PropertyW(devInst, ref key, out propType, buffer, ref size, 0);
            if (cr == 0 && size >= 1)
            {
                return buffer[0];
            }
            return -1;
        }

        private static string GetDevNodeString(uint devInst, DEVPROPKEY key)
        {
            uint propType;
            byte[] buffer = new byte[512];
            uint size = (uint)buffer.Length;
            uint cr = CM_Get_DevNode_PropertyW(devInst, ref key, out propType, buffer, ref size, 0);
            if (cr == 0 && size >= 2)
            {
                return Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0');
            }
            return null;
        }

        private static string GetRegistryString(IntPtr devInfoSet, ref SP_DEVINFO_DATA devInfo, uint property)
        {
            uint regType;
            byte[] buffer = new byte[512];
            uint reqSize;
            if (SetupDiGetDeviceRegistryProperty(devInfoSet, ref devInfo, property, out regType, buffer, (uint)buffer.Length, out reqSize))
            {
                int len = (int)Math.Min(reqSize, (uint)buffer.Length);
                if (len >= 2)
                    return Encoding.Unicode.GetString(buffer, 0, len).TrimEnd('\0');
            }
            return null;
        }

        private static string GetInstanceId(IntPtr devInfoSet, ref SP_DEVINFO_DATA devInfo)
        {
            StringBuilder sb = new StringBuilder(512);
            int reqSize;
            if (SetupDiGetDeviceInstanceId(devInfoSet, ref devInfo, sb, sb.Capacity, out reqSize))
                return sb.ToString();
            return null;
        }

        private static string CleanDeviceName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Wireless Device";
            return name.Replace("Hands-Free AG Audio", "")
                       .Replace("Stereo", "")
                       .Trim(' ', '-', '(', ')');
        }

        public static DeviceCategory InferCategory(string name, string devClass)
        {
            string lower = (name ?? "").ToLowerInvariant();
            string cls = (devClass ?? "").ToLowerInvariant();

            if (lower.Contains("mouse") || lower.Contains("ratón") || lower.Contains("raton") ||
                lower.Contains("mx master") || lower.Contains("viper") || lower.Contains("deathadder") ||
                lower.Contains("superlight") || lower.Contains("g305") || lower.Contains("g502") ||
                lower.Contains("aerox") || lower.Contains("model o") || lower.Contains("g pro"))
                return DeviceCategory.Mouse;

            if (lower.Contains("keyboard") || lower.Contains("teclado") || lower.Contains("keychron") ||
                lower.Contains("g915") || lower.Contains("mx keys") || lower.Contains("blackwidow") ||
                lower.Contains("apex pro"))
                return DeviceCategory.Keyboard;

            if (lower.Contains("headset") || lower.Contains("headphone") || lower.Contains("auricular") ||
                lower.Contains("airpods") || lower.Contains("buds") || lower.Contains("wh-1000") ||
                lower.Contains("wf-1000") || lower.Contains("arctis") || lower.Contains("cloud") ||
                lower.Contains("barracuda") || lower.Contains("hs80") || lower.Contains("audio") ||
                lower.Contains("g733") || lower.Contains("g535") ||
                lower.Contains("g435") || cls.Contains("audio") || cls.Contains("media"))
                return DeviceCategory.Headset;

            if (lower.Contains("controller") || lower.Contains("gamepad") || lower.Contains("mando") ||
                lower.Contains("xbox") || lower.Contains("dualsense") || lower.Contains("dualshock") ||
                lower.Contains("wireless controller") || lower.Contains("joy-con"))
                return DeviceCategory.Controller;

            if (cls.Contains("bluetooth"))
                return DeviceCategory.Bluetooth;

            return DeviceCategory.Other;
        }
    }
}
