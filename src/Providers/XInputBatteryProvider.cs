using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.Providers
{
    /// <summary>
    /// Detects Xbox 360 / Xbox One / Xbox Series wireless controllers and headsets via XInput.
    /// </summary>
    public class XInputBatteryProvider : IBatteryProvider
    {
        public string ProviderName { get { return "XInput"; } }

        private const int XUSER_MAX_COUNT = 4;
        private const byte BATTERY_DEVTYPE_GAMEPAD = 0x00;
        private const byte BATTERY_TYPE_DISCONNECTED = 0x00;
        private const byte BATTERY_TYPE_WIRED = 0x01;
        private const byte BATTERY_LEVEL_EMPTY = 0x00;
        private const byte BATTERY_LEVEL_LOW = 0x01;
        private const byte BATTERY_LEVEL_MEDIUM = 0x02;
        private const byte BATTERY_LEVEL_FULL = 0x03;

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_BATTERY_INFORMATION
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetBatteryInformation")]
        private static extern uint XInputGetBatteryInformation_14(
            uint dwUserIndex,
            byte devType,
            out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetBatteryInformation")]
        private static extern uint XInputGetBatteryInformation_13(
            uint dwUserIndex,
            byte devType,
            out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        private static bool? _use14;

        public List<DeviceBatteryInfo> GetDevices()
        {
            var results = new List<DeviceBatteryInfo>();

            for (uint i = 0; i < XUSER_MAX_COUNT; i++)
            {
                XINPUT_BATTERY_INFORMATION info;
                uint res = TryGetBatteryInfo(i, BATTERY_DEVTYPE_GAMEPAD, out info);
                if (res != 0)
                    continue;

                if (info.BatteryType == BATTERY_TYPE_DISCONNECTED)
                    continue;

                bool isWired = (info.BatteryType == BATTERY_TYPE_WIRED);
                int percent = MapBatteryLevel(info.BatteryLevel);

                results.Add(new DeviceBatteryInfo
                {
                    Id = "XInput_Controller_" + i,
                    Name = string.Format("Xbox Wireless Controller #{0}", i + 1),
                    Category = DeviceCategory.Controller,
                    BatteryPercent = isWired ? 100 : percent,
                    IsCharging = isWired,
                    Source = ProviderName,
                    IsConnected = true,
                    LastUpdated = DateTime.Now
                });
            }

            return results;
        }

        private static uint TryGetBatteryInfo(uint userIndex, byte devType, out XINPUT_BATTERY_INFORMATION info)
        {
            info = new XINPUT_BATTERY_INFORMATION();
            if (_use14 != false)
            {
                try
                {
                    uint r = XInputGetBatteryInformation_14(userIndex, devType, out info);
                    _use14 = true;
                    return r;
                }
                catch (DllNotFoundException)
                {
                    _use14 = false;
                }
            }

            try
            {
                return XInputGetBatteryInformation_13(userIndex, devType, out info);
            }
            catch
            {
                return 1167; // ERROR_DEVICE_NOT_CONNECTED
            }
        }

        private static int MapBatteryLevel(byte level)
        {
            switch (level)
            {
                case BATTERY_LEVEL_EMPTY: return 5;
                case BATTERY_LEVEL_LOW: return 25;
                case BATTERY_LEVEL_MEDIUM: return 65;
                case BATTERY_LEVEL_FULL: return 100;
                default: return 50;
            }
        }
    }
}
