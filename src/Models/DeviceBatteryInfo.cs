using System;

namespace WirelessBatteryMonitor.Models
{
    public enum DeviceCategory
    {
        Mouse,
        Keyboard,
        Headset,
        Controller,
        Bluetooth,
        Other
    }

    public class DeviceBatteryInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public DeviceCategory Category { get; set; }
        public int BatteryPercent { get; set; }
        public bool IsCharging { get; set; }
        public bool IsConnected { get; set; }
        public string Source { get; set; }
        public DateTime LastUpdated { get; set; }

        public DeviceBatteryInfo()
        {
            IsConnected = true;
            LastUpdated = DateTime.Now;
        }
    }
}
