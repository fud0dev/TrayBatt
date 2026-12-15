using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace WirelessBatteryMonitor.Services
{
    public class AppSettings
    {
        public int PollIntervalSeconds { get; set; }
        public int LowBatteryThreshold { get; set; }
        public bool NotifyLowBattery { get; set; }
        public string PinnedDeviceId { get; set; }
        public bool StartWithWindows { get; set; }
        public bool ShowTaskbarBar { get; set; }
        public int? TaskbarBarX { get; set; }
        public int? TaskbarBarY { get; set; }

        public AppSettings()
        {
            PollIntervalSeconds = 60;
            LowBatteryThreshold = 20;
            NotifyLowBattery = true;
            PinnedDeviceId = string.Empty;
            StartWithWindows = false;
            ShowTaskbarBar = true;
        }
    }

    public static class SettingsService
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunName = "TrayBatt";

        private static string SettingsDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TrayBatt");
            }
        }

        private static string SettingsPath
        {
            get { return Path.Combine(SettingsDir, "settings.ini"); }
        }

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (File.Exists(SettingsPath))
                {
                    foreach (string rawLine in File.ReadAllLines(SettingsPath))
                    {
                        string line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;

                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();

                        int intVal;
                        bool boolVal;
                        if (key == "PollIntervalSeconds" && int.TryParse(val, out intVal))
                            settings.PollIntervalSeconds = Math.Max(60, Math.Min(3600, intVal));
                        else if (key == "LowBatteryThreshold" && int.TryParse(val, out intVal))
                            settings.LowBatteryThreshold = Math.Max(5, Math.Min(50, intVal));
                        else if (key == "NotifyLowBattery" && bool.TryParse(val, out boolVal))
                            settings.NotifyLowBattery = boolVal;
                        else if (key == "ShowTaskbarBar" && bool.TryParse(val, out boolVal))
                            settings.ShowTaskbarBar = boolVal;
                        else if (key == "TaskbarBarX" && int.TryParse(val, out intVal))
                            settings.TaskbarBarX = intVal;
                        else if (key == "TaskbarBarY" && int.TryParse(val, out intVal))
                            settings.TaskbarBarY = intVal;
                        else if (key == "StartWithWindows" && bool.TryParse(val, out boolVal))
                            settings.StartWithWindows = boolVal;
                        else if (key == "PinnedDeviceId")
                            settings.PinnedDeviceId = val;
                    }
                }
            }
            catch
            {
                // Fallback to defaults if file is unreadable
            }

            if (settings.StartWithWindows || IsStartupEnabled())
            {
                settings.StartWithWindows = true;
                SetStartupEnabled(true);
            }
            return settings;
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                    Directory.CreateDirectory(SettingsDir);

                var lines = new List<string>
                {
                    "PollIntervalSeconds=" + settings.PollIntervalSeconds,
                    "LowBatteryThreshold=" + settings.LowBatteryThreshold,
                    "NotifyLowBattery=" + settings.NotifyLowBattery,
                    "ShowTaskbarBar=" + settings.ShowTaskbarBar,
                    "StartWithWindows=" + settings.StartWithWindows,
                    "TaskbarBarX=" + (settings.TaskbarBarX.HasValue ? settings.TaskbarBarX.Value.ToString() : ""),
                    "TaskbarBarY=" + (settings.TaskbarBarY.HasValue ? settings.TaskbarBarY.Value.ToString() : ""),
                    "PinnedDeviceId=" + (settings.PinnedDeviceId ?? string.Empty)
                };
                File.WriteAllLines(SettingsPath, lines.ToArray());
            }
            catch
            {
                // Ignore disk write errors
            }

            SetStartupEnabled(settings.StartWithWindows);
        }

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRunName);
                    if (val == null) return false;
                    string path = val.ToString().Trim().Trim('"');
                    return !string.IsNullOrEmpty(path) && File.Exists(path);
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppRunName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppRunName) != null)
                            key.DeleteValue(AppRunName, false);
                    }
                }
            }
            catch
            {
                // Ignore registry permission errors
            }
        }
    }
}
