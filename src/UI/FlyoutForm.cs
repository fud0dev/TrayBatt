using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WirelessBatteryMonitor.Models;
using WirelessBatteryMonitor.Services;

namespace WirelessBatteryMonitor.UI
{
    public class FlyoutForm : Form
    {
        private readonly AppSettings _settings;
        private readonly Action _onRefreshRequested;
        private readonly Action<AppSettings> _onSettingsSaved;
        private readonly Action _onExitRequested;

        private Panel _headerPanel;
        private Label _titleLabel;
        private Label _subtitleLabel;
        private Button _refreshBtn;
        private Button _settingsBtn;
        private Button _closeBtn;

        private Panel _devicesContainer;
        private Panel _settingsPanel;

        private ComboBox _pollCombo;
        private ComboBox _thresholdCombo;
        private CheckBox _notifyCheck;
        private CheckBox _startupCheck;
        private CheckBox _taskbarBarCheck;

        private List<DeviceBatteryInfo> _devices = new List<DeviceBatteryInfo>();
        private bool _showingSettings;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        public FlyoutForm(
            AppSettings settings,
            Action onRefreshRequested,
            Action<AppSettings> onSettingsSaved,
            Action onExitRequested)
        {
            _settings = settings;
            _onRefreshRequested = onRefreshRequested;
            _onSettingsSaved = onSettingsSaved;
            _onExitRequested = onExitRequested;

            InitializeForm();
            BuildHeader();
            BuildDevicesPanel();
            BuildSettingsPanel();
        }

        private void InitializeForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(24, 24, 27);
            ForeColor = Color.White;
            Width = 370;
            Height = 420;
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.5f);

            Deactivate += (s, e) =>
            {
                if (Visible) Hide();
            };

            Paint += (s, e) =>
            {
                using (Pen border = new Pen(Color.FromArgb(63, 63, 70), 1))
                {
                    e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
                }
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int pref = DWMWCP_ROUND;
                DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
            }
            catch
            {
                // Ignore on older Windows 10 builds
            }
        }

        private void BuildHeader()
        {
            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(16, 12, 12, 8),
                BackColor = Color.FromArgb(24, 24, 27)
            };

            _titleLabel = new Label
            {
                Text = "TrayBatt",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(16, 12)
            };

            _subtitleLabel = new Label
            {
                Text = "Scanning devices...",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(161, 161, 170),
                AutoSize = true,
                Location = new Point(16, 35)
            };

            _closeBtn = CreateIconButton("X", Width - 42, 14, "Quit");
            _closeBtn.Click += (s, e) =>
            {
                if (_onExitRequested != null) _onExitRequested();
            };

            _settingsBtn = CreateIconButton("⚙", Width - 78, 14, "Settings");
            _settingsBtn.Click += (s, e) => ToggleSettings();

            _refreshBtn = CreateIconButton("↻", Width - 114, 14, "Refresh now");
            _refreshBtn.Click += (s, e) =>
            {
                if (_onRefreshRequested != null) _onRefreshRequested();
            };

            _headerPanel.Controls.Add(_titleLabel);
            _headerPanel.Controls.Add(_subtitleLabel);
            _headerPanel.Controls.Add(_refreshBtn);
            _headerPanel.Controls.Add(_settingsBtn);
            _headerPanel.Controls.Add(_closeBtn);

            Controls.Add(_headerPanel);
        }

        private Button CreateIconButton(string text, int x, int y, string tooltip)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(30, 30),
                Location = new Point(x, y),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = Color.FromArgb(228, 228, 231),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(63, 63, 70);
            var tip = new ToolTip();
            tip.SetToolTip(btn, tooltip);
            return btn;
        }

        private void BuildDevicesPanel()
        {
            _devicesContainer = new Panel
            {
                Location = new Point(12, 66),
                Size = new Size(Width - 24, Height - 78),
                AutoScroll = true,
                BackColor = Color.FromArgb(24, 24, 27)
            };
            Controls.Add(_devicesContainer);
        }

        private void BuildSettingsPanel()
        {
            _settingsPanel = new Panel
            {
                Location = new Point(16, 70),
                Size = new Size(Width - 32, Height - 86),
                BackColor = Color.FromArgb(24, 24, 27),
                Visible = false
            };

            var lblPoll = new Label
            {
                Text = "Refresh interval:",
                ForeColor = Color.FromArgb(212, 212, 216),
                Location = new Point(4, 10),
                AutoSize = true
            };
            _pollCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(180, 6),
                Width = 140,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pollCombo.Items.AddRange(new object[]
            {
                "1 minute",
                "2 minutes",
                "5 minutes",
                "10 minutes",
                "15 minutes",
                "30 minutes",
                "45 minutes",
                "60 minutes"
            });

            var lblThresh = new Label
            {
                Text = "Low battery threshold:",
                ForeColor = Color.FromArgb(212, 212, 216),
                Location = new Point(4, 52),
                AutoSize = true
            };
            _thresholdCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(180, 48),
                Width = 140,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _thresholdCombo.Items.AddRange(new object[] { "10%", "15%", "20%", "30%" });

            _notifyCheck = new CheckBox
            {
                Text = "Show low battery notifications",
                ForeColor = Color.FromArgb(228, 228, 231),
                Location = new Point(4, 96),
                AutoSize = true
            };

            _startupCheck = new CheckBox
            {
                Text = "Start automatically with Windows",
                ForeColor = Color.FromArgb(228, 228, 231),
                Location = new Point(4, 128),
                AutoSize = true
            };

            _taskbarBarCheck = new CheckBox
            {
                Text = "Show widget on taskbar (draggable)",
                ForeColor = Color.FromArgb(228, 228, 231),
                Location = new Point(4, 160),
                AutoSize = true
            };

            var saveBtn = new Button
            {
                Text = "Save Settings",
                Size = new Size(140, 34),
                Location = new Point(4, 200),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            saveBtn.FlatAppearance.BorderSize = 0;
            saveBtn.Click += (s, e) => SaveSettingsFromUi();

            var cancelBtn = new Button
            {
                Text = "Back",
                Size = new Size(90, 34),
                Location = new Point(154, 200),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(39, 39, 42),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            cancelBtn.FlatAppearance.BorderSize = 0;
            cancelBtn.Click += (s, e) => ToggleSettings();

            _settingsPanel.Controls.AddRange(new Control[]
            {
                lblPoll, _pollCombo, lblThresh, _thresholdCombo,
                _notifyCheck, _startupCheck, _taskbarBarCheck, saveBtn, cancelBtn
            });

            Controls.Add(_settingsPanel);
        }

        private void ToggleSettings()
        {
            _showingSettings = !_showingSettings;
            if (_showingSettings)
            {
                LoadSettingsIntoUi();
                _devicesContainer.Visible = false;
                _settingsPanel.Visible = true;
            }
            else
            {
                _settingsPanel.Visible = false;
                _devicesContainer.Visible = true;
            }

            AdjustFlyoutHeight();
        }

        private void AdjustFlyoutHeight()
        {
            int oldHeight = Height;
            int targetHeight = _showingSettings
                ? 330
                : Math.Max(260, Math.Min(480, 90 + Math.Max(1, _devices.Count) * 84));

            Height = targetHeight;
            _devicesContainer.Height = Height - 78;
            _settingsPanel.Height = Height - 86;

            if (Visible)
            {
                Top -= (targetHeight - oldHeight);
            }
        }

        private void LoadSettingsIntoUi()
        {
            int mins = Math.Max(1, _settings.PollIntervalSeconds / 60);
            string pollText = mins == 1 ? "1 minute" : mins + " minutes";
            int pollIdx = _pollCombo.Items.IndexOf(pollText);
            _pollCombo.SelectedIndex = pollIdx >= 0 ? pollIdx : 0;

            string threshText = _settings.LowBatteryThreshold + "%";
            int threshIdx = _thresholdCombo.Items.IndexOf(threshText);
            _thresholdCombo.SelectedIndex = threshIdx >= 0 ? threshIdx : 2;

            _notifyCheck.Checked = _settings.NotifyLowBattery;
            _startupCheck.Checked = _settings.StartWithWindows;
            _taskbarBarCheck.Checked = _settings.ShowTaskbarBar;
        }

        private void SaveSettingsFromUi()
        {
            string pollSel = (_pollCombo.SelectedItem ?? "1 minute").ToString();
            int pollMin;
            if (int.TryParse(pollSel.Split(' ')[0], out pollMin))
                _settings.PollIntervalSeconds = pollMin * 60;

            string threshSel = (_thresholdCombo.SelectedItem ?? "20%").ToString().Replace("%", "");
            int threshVal;
            if (int.TryParse(threshSel, out threshVal))
                _settings.LowBatteryThreshold = threshVal;

            _settings.NotifyLowBattery = _notifyCheck.Checked;
            _settings.StartWithWindows = _startupCheck.Checked;
            _settings.ShowTaskbarBar = _taskbarBarCheck.Checked;

            if (_onSettingsSaved != null)
                _onSettingsSaved(_settings);

            ToggleSettings();
        }

        public void UpdateDevices(List<DeviceBatteryInfo> devices)
        {
            _devices = devices ?? new List<DeviceBatteryInfo>();
            _subtitleLabel.Text = _devices.Count == 0
                ? "No wireless devices detected"
                : string.Format("{0} device{1} · Updated {2}",
                    _devices.Count,
                    _devices.Count == 1 ? "" : "s",
                    DateTime.Now.ToString("HH:mm:ss"));

            RenderDeviceCards();
        }

        private void RenderDeviceCards()
        {
            _devicesContainer.SuspendLayout();
            _devicesContainer.Controls.Clear();

            if (_devices.Count == 0)
            {
                var emptyLabel = new Label
                {
                    Text = "No wireless devices reporting battery right now.\n\nSupported devices:\n• Bluetooth & BLE peripherals (mice, keyboards, headsets)\n• Xbox Wireless Controllers (XInput)\n• Sony DualSense & DualShock 4 (HID)",
                    ForeColor = Color.FromArgb(161, 161, 170),
                    Font = new Font("Segoe UI", 9.5f),
                    Location = new Point(12, 24),
                    Size = new Size(_devicesContainer.Width - 28, 180)
                };
                _devicesContainer.Controls.Add(emptyLabel);
                _devicesContainer.ResumeLayout();
                return;
            }

            int y = 4;
            int cardWidth = _devicesContainer.Width - 18;
            foreach (DeviceBatteryInfo dev in _devices)
            {
                Panel card = CreateDeviceCard(dev, cardWidth, y);
                _devicesContainer.Controls.Add(card);
                y += card.Height + 8;
            }

            _devicesContainer.ResumeLayout();
        }

        private Panel CreateDeviceCard(DeviceBatteryInfo dev, int width, int top)
        {
            bool isPinned = string.Equals(_settings.PinnedDeviceId, dev.Id, StringComparison.OrdinalIgnoreCase);
            Color accent = TrayIconRenderer.GetBatteryColor(dev.BatteryPercent, dev.IsCharging);

            var card = new Panel
            {
                Location = new Point(4, top),
                Size = new Size(width, 76),
                BackColor = Color.FromArgb(39, 39, 42)
            };

            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                // Progress track
                int barX = 14;
                int barY = 58;
                int barW = card.Width - 28;
                int barH = 6;
                using (SolidBrush track = new SolidBrush(Color.FromArgb(63, 63, 70)))
                    e.Graphics.FillRectangle(track, barX, barY, barW, barH);

                int fillW = (int)Math.Round(barW * (Math.Max(0, Math.Min(100, dev.BatteryPercent)) / 100.0));
                if (fillW > 0)
                {
                    using (SolidBrush fill = new SolidBrush(accent))
                        e.Graphics.FillRectangle(fill, barX, barY, fillW, barH);
                }
            };

            var nameLabel = new Label
            {
                Text = GetCategoryGlyph(dev.Category) + "  " + dev.Name,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(12, 10),
                Size = new Size(width - 115, 22),
                AutoEllipsis = true
            };

            var sourceLabel = new Label
            {
                Text = dev.Source + (dev.IsCharging ? " · Charging ⚡" : ""),
                Font = new Font("Segoe UI", 8.2f),
                ForeColor = dev.IsCharging ? Color.FromArgb(56, 189, 248) : Color.FromArgb(161, 161, 170),
                Location = new Point(12, 33),
                Size = new Size(width - 115, 18)
            };

            var pctLabel = new Label
            {
                Text = dev.BatteryPercent + "%",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = accent,
                TextAlign = ContentAlignment.MiddleRight,
                Location = new Point(width - 98, 10),
                Size = new Size(56, 28)
            };

            var pinBtn = new Button
            {
                Text = isPinned ? "★" : "☆",
                Size = new Size(26, 26),
                Location = new Point(width - 36, 11),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = isPinned ? Color.FromArgb(250, 204, 21) : Color.FromArgb(161, 161, 170),
                Font = new Font("Segoe UI", 11f),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            pinBtn.FlatAppearance.BorderSize = 0;
            pinBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(63, 63, 70);
            var tip = new ToolTip();
            tip.SetToolTip(pinBtn, isPinned ? "Pinned to tray icon" : "Pin device to tray icon");
            pinBtn.Click += (s, e) =>
            {
                _settings.PinnedDeviceId = isPinned ? string.Empty : dev.Id;
                if (_onSettingsSaved != null) _onSettingsSaved(_settings);
                RenderDeviceCards();
            };

            card.Controls.Add(nameLabel);
            card.Controls.Add(sourceLabel);
            card.Controls.Add(pctLabel);
            card.Controls.Add(pinBtn);
            return card;
        }

        private static string GetCategoryGlyph(DeviceCategory cat)
        {
            switch (cat)
            {
                case DeviceCategory.Mouse: return "🖱";
                case DeviceCategory.Keyboard: return "⌨";
                case DeviceCategory.Headset: return "🎧";
                case DeviceCategory.Controller: return "🎮";
                case DeviceCategory.Bluetooth: return "ᛒ";
                default: return "🔋";
            }
        }

        public void ShowNearTray()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int targetHeight = _showingSettings
                ? 330
                : Math.Max(260, Math.Min(480, 90 + Math.Max(1, _devices.Count) * 84));
            Height = targetHeight;
            _devicesContainer.Height = Height - 78;
            _settingsPanel.Height = Height - 86;

            Left = wa.Right - Width - 12;
            Top = wa.Bottom - Height - 12;

            Show();
            Activate();
        }
    }
}
