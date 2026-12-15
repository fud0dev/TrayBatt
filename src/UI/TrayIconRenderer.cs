using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace WirelessBatteryMonitor.UI
{
    public static class TrayIconRenderer
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateBatteryIcon(int? percent, bool isCharging)
        {
            const int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                Color accent = GetBatteryColor(percent, isCharging);

                // Background rounded badge
                using (GraphicsPath bgPath = RoundedRect(new Rectangle(1, 1, size - 2, size - 2), 6))
                using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(245, 24, 24, 27)))
                using (Pen borderPen = new Pen(Color.FromArgb(180, 63, 63, 70), 1.2f))
                {
                    g.FillPath(bgBrush, bgPath);
                    g.DrawPath(borderPen, bgPath);
                }

                // Bottom progress bar
                int barMargin = 4;
                int barHeight = 4;
                int barY = size - barHeight - 4;
                int barMaxW = size - barMargin * 2;
                using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(63, 63, 70)))
                {
                    g.FillRectangle(trackBrush, barMargin, barY, barMaxW, barHeight);
                }

                if (percent.HasValue)
                {
                    int clamped = Math.Max(0, Math.Min(100, percent.Value));
                    int fillW = (int)Math.Round(barMaxW * (clamped / 100.0));
                    if (fillW > 0)
                    {
                        using (SolidBrush fillBrush = new SolidBrush(accent))
                        {
                            g.FillRectangle(fillBrush, barMargin, barY, fillW, barHeight);
                        }
                    }
                }

                // Percentage text
                string text = percent.HasValue ? percent.Value.ToString() : "--";
                float fontSize = text.Length >= 3 ? 10.5f : 12.5f;
                using (Font font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush textBrush = new SolidBrush(percent.HasValue ? Color.White : Color.FromArgb(161, 161, 170)))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, font, textBrush, new RectangleF(0, 1, size, size - 9), sf);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        public static Color GetBatteryColor(int? percent, bool isCharging)
        {
            if (isCharging)
                return Color.FromArgb(56, 189, 248); // Sky blue
            if (!percent.HasValue)
                return Color.FromArgb(113, 113, 122); // Gray
            if (percent.Value <= 20)
                return Color.FromArgb(239, 68, 68); // Red
            if (percent.Value <= 50)
                return Color.FromArgb(245, 158, 11); // Amber
            return Color.FromArgb(34, 197, 94); // Green
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
