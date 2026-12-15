using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.UI
{
    /// <summary>
    /// Compact always-on-top widget placed on a monitor's Windows taskbar (far left by default,
    /// draggable anywhere) showing each wireless device icon, stylish percentage, and color bar.
    /// </summary>
    public class TaskbarBarForm : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private List<DeviceBatteryInfo> _devices = new List<DeviceBatteryInfo>();
        private Screen _targetScreen;
        private readonly Action<TaskbarBarForm> _onLeftClick;
        private readonly Action<int, int> _onPositionChanged;
        private readonly System.Windows.Forms.Timer _topmostTimer;
        private bool _userEnabled = true;
        private bool _hiddenByFullscreen;

        private bool _dragging;
        private bool _movedDuringDrag;
        private Point _dragStartMouse;
        private Point _dragStartForm;

        public TaskbarBarForm(
            Screen targetScreen,
            int? savedX,
            int? savedY,
            Action<TaskbarBarForm> onLeftClick,
            Action<int, int> onPositionChanged,
            ContextMenuStrip contextMenu)
        {
            _targetScreen = targetScreen ?? Screen.PrimaryScreen;
            _onLeftClick = onLeftClick;
            _onPositionChanged = onPositionChanged;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(18, 18, 18);
            TransparencyKey = Color.FromArgb(18, 18, 18);
            DoubleBuffered = true;
            Height = 32;
            Width = 110;
            Cursor = Cursors.Hand;
            ContextMenuStrip = contextMenu;

            if (savedX.HasValue && savedY.HasValue)
            {
                Location = new Point(savedX.Value, savedY.Value);
            }
            else
            {
                SnapToFarLeftOfTaskbar();
            }

            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            MouseUp += OnMouseUpHandler;

            _topmostTimer = new System.Windows.Forms.Timer { Interval = 750 };
            _topmostTimer.Tick += (s, e) => OnMaintenanceTick();
            _topmostTimer.Start();
        }

        public void SetUserEnabled(bool enabled)
        {
            _userEnabled = enabled;
            if (!enabled)
            {
                _hiddenByFullscreen = false;
                if (Visible) Hide();
            }
            else
            {
                OnMaintenanceTick();
                if (!_hiddenByFullscreen && !Visible) Show();
            }
        }

        private void OnMaintenanceTick()
        {
            if (!_userEnabled) return;

            bool isFullscreen = IsFullscreenAppOnTargetScreen();
            if (isFullscreen)
            {
                if (Visible)
                {
                    _hiddenByFullscreen = true;
                    Hide();
                }
                return;
            }

            if (_hiddenByFullscreen)
            {
                _hiddenByFullscreen = false;
                if (!Visible) Show();
            }

            if (Visible && !_dragging)
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        private bool IsFullscreenAppOnTargetScreen()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle)
                return false;

            if (!IsWindowVisible(fg) || IsIconic(fg))
                return false;

            var cls = new StringBuilder(64);
            if (GetClassName(fg, cls, cls.Capacity) > 0)
            {
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd")
                    return false;
            }

            RECT r;
            if (!GetWindowRect(fg, out r))
                return false;

            Rectangle b = _targetScreen.Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
        }

        public void SnapToFarLeftOfTaskbar()
        {
            Rectangle bounds = _targetScreen.Bounds;
            Rectangle wa = _targetScreen.WorkingArea;
            int taskbarHeight = bounds.Bottom - wa.Bottom;
            if (taskbarHeight < 36) taskbarHeight = 48;

            int y = bounds.Bottom - taskbarHeight + (taskbarHeight - Height) / 2;
            Location = new Point(bounds.Left + 8, y);
        }

        public void UpdateDevices(List<DeviceBatteryInfo> devices)
        {
            _devices = devices ?? new List<DeviceBatteryInfo>();
            int itemWidth = 68;
            int padding = 10;
            int targetWidth = _devices.Count == 0
                ? 100
                : padding + _devices.Count * itemWidth;

            if (Width != targetWidth)
                Width = targetWidth;

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            if (_devices.Count == 0)
            {
                using (Font f = new Font("Segoe UI", 8.5f, FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(161, 161, 170)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("TrayBatt --", f, b, new RectangleF(0, 0, Width, Height), sf);
                }
                return;
            }

            int x = 8;
            using (Font font = new Font("Segoe UI", 9.5f, FontStyle.Regular))
            {
                for (int i = 0; i < _devices.Count; i++)
                {
                    DeviceBatteryInfo dev = _devices[i];
                    Color textColor = GetBarTextColor(dev.BatteryPercent, dev.IsCharging);

                    DeviceGlyphRenderer.DrawDeviceGlyph(
                        g,
                        dev.Category,
                        new RectangleF(x, 7.5f, 17, 17),
                        Color.FromArgb(240, 240, 240));

                    string pctText = dev.BatteryPercent + "%" + (dev.IsCharging ? "⚡" : "");
                    using (SolidBrush textBrush = new SolidBrush(textColor))
                    {
                        g.DrawString(pctText, font, textBrush, x + 21f, 7.5f, StringFormat.GenericTypographic);
                    }

                    x += 68;
                }
            }
        }

        private static Color GetBarTextColor(int percent, bool isCharging)
        {
            if (isCharging)
                return Color.FromArgb(56, 189, 248);  // Sky blue when charging
            if (percent < 20)
                return Color.FromArgb(248, 113, 113); // Red below 20%
            if (percent >= 50)
                return Color.FromArgb(74, 222, 128);  // Green at >=50%
            return Color.FromArgb(251, 146, 60);      // Orange between 20% and 49%
        }

        private void OnMouseDownHandler(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _movedDuringDrag = false;
                _dragStartMouse = Cursor.Position;
                _dragStartForm = Location;
            }
        }

        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Point cur = Cursor.Position;
            int dx = cur.X - _dragStartMouse.X;
            int dy = cur.Y - _dragStartMouse.Y;
            if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)
                _movedDuringDrag = true;

            if (_movedDuringDrag)
            {
                Location = new Point(_dragStartForm.X + dx, _dragStartForm.Y + dy);
            }
        }

        private void OnMouseUpHandler(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _dragging = false;
            if (_movedDuringDrag)
            {
                if (_onPositionChanged != null)
                    _onPositionChanged(Location.X, Location.Y);
            }
            else
            {
                if (_onLeftClick != null)
                    _onLeftClick(this);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _topmostTimer != null)
                _topmostTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
