using System.Collections.Generic;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.Providers
{
    public interface IBatteryProvider
    {
        string ProviderName { get; }
        List<DeviceBatteryInfo> GetDevices();
    }
}
