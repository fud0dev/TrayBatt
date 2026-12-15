using System;
using System.Collections.Generic;
using System.Linq;
using WirelessBatteryMonitor.Models;
using WirelessBatteryMonitor.Providers;

namespace WirelessBatteryMonitor.Services
{
    public class BatteryMonitorService
    {
        private readonly List<IBatteryProvider> _providers;
        private readonly Dictionary<string, DateTime> _lastNotifiedLow = new Dictionary<string, DateTime>();
        private List<DeviceBatteryInfo> _latestDevices = new List<DeviceBatteryInfo>();

        public event Action<List<DeviceBatteryInfo>> DevicesUpdated;
        public event Action<DeviceBatteryInfo> LowBatteryAlert;

        public BatteryMonitorService()
        {
            _providers = new List<IBatteryProvider>
            {
                new HidBatteryProvider(),
                new XInputBatteryProvider(),
                new PnpBatteryProvider()
            };
        }

        public List<DeviceBatteryInfo> GetCachedDevices()
        {
            return new List<DeviceBatteryInfo>(_latestDevices);
        }

        public List<DeviceBatteryInfo> Refresh(AppSettings settings)
        {
            var aggregated = new Dictionary<string, DeviceBatteryInfo>(StringComparer.OrdinalIgnoreCase);

            foreach (IBatteryProvider provider in _providers)
            {
                try
                {
                    List<DeviceBatteryInfo> items = provider.GetDevices();
                    foreach (DeviceBatteryInfo item in items)
                    {
                        if (item == null || string.IsNullOrWhiteSpace(item.Name))
                            continue;

                        string dedupKey = NormalizeKey(item.Name);
                        if (!aggregated.ContainsKey(dedupKey))
                        {
                            aggregated[dedupKey] = item;
                        }
                    }
                }
                catch
                {
                    // Isolate provider failures so other providers keep working
                }
            }

            var sorted = aggregated.Values
                .OrderBy(d => d.BatteryPercent)
                .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _latestDevices = sorted;

            if (DevicesUpdated != null)
                DevicesUpdated(sorted);

            if (settings != null && settings.NotifyLowBattery)
                CheckLowBattery(sorted, settings.LowBatteryThreshold);

            return sorted;
        }

        private void CheckLowBattery(List<DeviceBatteryInfo> devices, int threshold)
        {
            DateTime now = DateTime.Now;
            foreach (DeviceBatteryInfo dev in devices)
            {
                if (dev.IsCharging || dev.BatteryPercent > threshold)
                {
                    if (_lastNotifiedLow.ContainsKey(dev.Id))
                        _lastNotifiedLow.Remove(dev.Id);
                    continue;
                }

                DateTime lastTime;
                if (!_lastNotifiedLow.TryGetValue(dev.Id, out lastTime) || (now - lastTime).TotalMinutes >= 30)
                {
                    _lastNotifiedLow[dev.Id] = now;
                    if (LowBatteryAlert != null)
                        LowBatteryAlert(dev);
                }
            }
        }

        private static string NormalizeKey(string name)
        {
            return name.Trim().ToLowerInvariant();
        }
    }
}
