using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using WirelessBatteryMonitor.Models;
using WirelessBatteryMonitor.Services;
using WirelessBatteryMonitor.UI;

namespace WirelessBatteryMonitor
{
    internal static class Program
    {
        public const string ShowEventName = "TrayBatt_ShowFlyout_Event";

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "TrayBatt_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var showEvent = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            showEvent.Set();
                        }
                    }
                    catch
                    {
                        // Ignore if handle is not ready yet
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApplicationContext());
            }
        }
    }

    internal class TrayApplicationContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _contextMenu;
        private readonly BatteryMonitorService _monitor;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly FlyoutForm _flyout;
        private readonly List<TaskbarBarForm> _taskbarBars = new List<TaskbarBarForm>();
        private readonly EventWaitHandle _showEvent;
        private readonly RegisteredWaitHandle _registeredWait;
        private AppSettings _settings;
        private Icon _currentIcon;
        private int _refreshing;

        public TrayApplicationContext()
        {
            _settings = SettingsService.Load();
            _monitor = new BatteryMonitorService();

            _flyout = new FlyoutForm(
                _settings,
                RefreshNow,
                OnSettingsSaved,
                ExitApplication);

            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.Add("Open TrayBatt", null, (s, e) => ToggleFlyout());
            _contextMenu.Items.Add("Snap Taskbar Bars to Left", null, (s, e) => SnapBarToLeft());
            _contextMenu.Items.Add("Refresh Now", null, (s, e) => RefreshNow());
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add("Exit", null, (s, e) => ExitApplication());

            RebuildTaskbarBars();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            _currentIcon = TrayIconRenderer.CreateBatteryIcon(null, false);
            _trayIcon = new NotifyIcon
            {
                Icon = _currentIcon,
                Text = "TrayBatt",
                ContextMenuStrip = _contextMenu,
                Visible = true
            };

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    ToggleFlyout();
            };

            _monitor.DevicesUpdated += OnDevicesUpdated;
            _monitor.LowBatteryAlert += OnLowBatteryAlert;

            _pollTimer = new System.Windows.Forms.Timer
            {
                Interval = _settings.PollIntervalSeconds * 1000
            };
            _pollTimer.Tick += (s, e) => RefreshNow();
            _pollTimer.Start();

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            _registeredWait = ThreadPool.RegisterWaitForSingleObject(
                _showEvent,
                (state, timedOut) =>
                {
                    if (!timedOut && _flyout != null && !_flyout.IsDisposed)
                    {
                        try
                        {
                            _flyout.BeginInvoke((Action)(() =>
                            {
                                RefreshNow();
                                _flyout.ShowNearTray();
                            }));
                        }
                        catch
                        {
                        }
                    }
                },
                null,
                -1,
                false);

            // Show flyout immediately on startup, then refresh in background
            _flyout.ShowNearTray();
            RefreshAsync();
        }

        private void RefreshNow()
        {
            RefreshAsync();
        }

        private void RefreshAsync()
        {
            if (Interlocked.Exchange(ref _refreshing, 1) == 1)
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    _monitor.Refresh(_settings);
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshing, 0);
                }
            });
        }

        private void OnDevicesUpdated(List<DeviceBatteryInfo> devices)
        {
            if (_flyout.InvokeRequired)
            {
                try
                {
                    _flyout.BeginInvoke((Action)(() => OnDevicesUpdated(devices)));
                }
                catch
                {
                }
                return;
            }

            _flyout.UpdateDevices(devices);
            foreach (TaskbarBarForm bar in _taskbarBars)
            {
                if (bar != null && !bar.IsDisposed)
                    bar.UpdateDevices(devices);
            }

            DeviceBatteryInfo primary = null;
            if (!string.IsNullOrEmpty(_settings.PinnedDeviceId))
            {
                primary = devices.FirstOrDefault(d =>
                    string.Equals(d.Id, _settings.PinnedDeviceId, StringComparison.OrdinalIgnoreCase));
            }
            if (primary == null && devices.Count > 0)
            {
                // Show lowest battery device by default so low devices stand out
                primary = devices[0];
            }

            Icon nextIcon = primary != null
                ? TrayIconRenderer.CreateBatteryIcon(primary.BatteryPercent, primary.IsCharging)
                : TrayIconRenderer.CreateBatteryIcon(null, false);

            Icon oldIcon = _currentIcon;
            _currentIcon = nextIcon;
            _trayIcon.Icon = nextIcon;
            if (oldIcon != null) oldIcon.Dispose();

            _trayIcon.Text = BuildTooltip(devices);
        }

        private static string BuildTooltip(List<DeviceBatteryInfo> devices)
        {
            if (devices == null || devices.Count == 0)
                return "TrayBatt\nNo wireless devices";

            var sb = new StringBuilder();
            foreach (DeviceBatteryInfo dev in devices.Take(3))
            {
                string line = string.Format("{0}: {1}%{2}",
                    dev.Name,
                    dev.BatteryPercent,
                    dev.IsCharging ? " ⚡" : "");
                if (sb.Length + line.Length + 1 > 62) break;
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(line);
            }
            return sb.ToString();
        }

        private void OnLowBatteryAlert(DeviceBatteryInfo dev)
        {
            if (_flyout.InvokeRequired)
            {
                try
                {
                    _flyout.BeginInvoke((Action)(() => OnLowBatteryAlert(dev)));
                }
                catch
                {
                }
                return;
            }

            _trayIcon.BalloonTipTitle = "Low Wireless Battery";
            _trayIcon.BalloonTipText = string.Format("{0} is at {1}% battery.", dev.Name, dev.BatteryPercent);
            _trayIcon.BalloonTipIcon = ToolTipIcon.Warning;
            _trayIcon.ShowBalloonTip(5000);
        }

        private void OnSettingsSaved(AppSettings updated)
        {
            _settings = updated;
            SettingsService.Save(_settings);
            _pollTimer.Interval = _settings.PollIntervalSeconds * 1000;
            foreach (TaskbarBarForm bar in _taskbarBars)
            {
                if (bar != null && !bar.IsDisposed)
                    bar.SetUserEnabled(_settings.ShowTaskbarBar);
            }
            OnDevicesUpdated(_monitor.GetCachedDevices());
        }

        private void ToggleFlyout()
        {
            if (_flyout.Visible)
            {
                _flyout.Hide();
            }
            else
            {
                _flyout.ShowNearTray();
                RefreshAsync();
            }
        }

        private void OnBarPositionChanged(int x, int y)
        {
            _settings.TaskbarBarX = x;
            _settings.TaskbarBarY = y;
            SettingsService.Save(_settings);
        }

        private void RebuildTaskbarBars()
        {
            foreach (TaskbarBarForm oldBar in _taskbarBars)
            {
                if (oldBar != null && !oldBar.IsDisposed)
                    oldBar.Close();
            }
            _taskbarBars.Clear();

            List<DeviceBatteryInfo> cached = _monitor.GetCachedDevices();
            foreach (Screen screen in Screen.AllScreens)
            {
                int? savedX = null;
                int? savedY = null;
                if (screen.Primary && _settings.TaskbarBarX.HasValue && _settings.TaskbarBarY.HasValue)
                {
                    Point p = new Point(_settings.TaskbarBarX.Value, _settings.TaskbarBarY.Value);
                    if (screen.Bounds.Contains(p))
                    {
                        savedX = p.X;
                        savedY = p.Y;
                    }
                }

                var bar = new TaskbarBarForm(
                    screen,
                    savedX,
                    savedY,
                    ToggleFlyoutFromBar,
                    screen.Primary ? (Action<int, int>)OnBarPositionChanged : null,
                    _contextMenu);
                bar.UpdateDevices(cached);
                bar.SetUserEnabled(_settings.ShowTaskbarBar);
                _taskbarBars.Add(bar);
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_flyout != null && !_flyout.IsDisposed)
            {
                try
                {
                    _flyout.BeginInvoke((Action)(() => RebuildTaskbarBars()));
                }
                catch
                {
                }
            }
        }

        private void SnapBarToLeft()
        {
            _settings.ShowTaskbarBar = true;
            _settings.TaskbarBarX = null;
            _settings.TaskbarBarY = null;
            SettingsService.Save(_settings);
            foreach (TaskbarBarForm bar in _taskbarBars)
            {
                bar.SnapToFarLeftOfTaskbar();
                bar.SetUserEnabled(true);
            }
        }

        private void ToggleFlyoutFromBar(TaskbarBarForm sourceBar)
        {
            if (_flyout.Visible)
            {
                _flyout.Hide();
            }
            else
            {
                _flyout.ShowNearTray();
                Screen scr = Screen.FromControl(sourceBar);
                Rectangle wa = scr.WorkingArea;
                int x = Math.Max(wa.Left + 8, Math.Min(wa.Right - _flyout.Width - 8, sourceBar.Left));
                _flyout.Location = new Point(x, wa.Bottom - _flyout.Height - 12);
                RefreshAsync();
            }
        }

        private void ExitApplication()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _pollTimer.Stop();
            if (_registeredWait != null) _registeredWait.Unregister(null);
            if (_showEvent != null) _showEvent.Close();
            foreach (TaskbarBarForm bar in _taskbarBars)
            {
                if (bar != null && !bar.IsDisposed) bar.Close();
            }
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentIcon != null) _currentIcon.Dispose();
            Application.Exit();
        }
    }
}
