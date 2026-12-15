using System.Drawing;
using System.Drawing.Drawing2D;
using WirelessBatteryMonitor.Models;

namespace WirelessBatteryMonitor.UI
{
    public static class DeviceGlyphRenderer
    {
        public static void DrawDeviceGlyph(Graphics g, DeviceCategory category, RectangleF bounds, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float x = bounds.X;
            float y = bounds.Y;
            float w = bounds.Width;
            float h = bounds.Height;

            using (Pen pen = new Pen(color, 1.4f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (category)
                {
                    case DeviceCategory.Mouse:
                    {
                        // Minimalist outline mouse with top-center divider line
                        float mw = w * 0.54f;
                        float mh = h * 0.80f;
                        float mx = x + (w - mw) / 2f;
                        float my = y + (h - mh) / 2f;
                        using (GraphicsPath body = RoundedRect(new RectangleF(mx, my, mw, mh), mw * 0.44f))
                        {
                            g.DrawPath(pen, body);
                        }
                        g.DrawLine(pen, x + w / 2f, my, x + w / 2f, my + mh * 0.36f);
                        break;
                    }
                    case DeviceCategory.Headset:
                    {
                        // Minimalist outline headset: clean headband arc + two outline earcups
                        float arcW = w * 0.72f;
                        float arcH = h * 0.66f;
                        float ax = x + (w - arcW) / 2f;
                        float ay = y + h * 0.12f;
                        g.DrawArc(pen, ax, ay, arcW, arcH, 180, 180);

                        float cupW = w * 0.20f;
                        float cupH = h * 0.34f;
                        float cupY = y + h * 0.46f;

                        g.DrawRectangle(pen, ax, cupY, cupW, cupH);
                        g.DrawRectangle(pen, ax + arcW - cupW, cupY, cupW, cupH);
                        break;
                    }
                    case DeviceCategory.Keyboard:
                    {
                        float kw = w * 0.86f;
                        float kh = h * 0.54f;
                        float kx = x + (w - kw) / 2f;
                        float ky = y + (h - kh) / 2f;
                        g.DrawRectangle(pen, kx, ky, kw, kh);
                        g.DrawLine(pen, kx + kw * 0.22f, ky + kh * 0.68f, kx + kw * 0.78f, ky + kh * 0.68f);
                        break;
                    }
                    case DeviceCategory.Controller:
                    {
                        float cw = w * 0.84f;
                        float ch = h * 0.52f;
                        float cx = x + (w - cw) / 2f;
                        float cy = y + (h - ch) / 2f;
                        using (GraphicsPath path = RoundedRect(new RectangleF(cx, cy, cw, ch), ch * 0.42f))
                        {
                            g.DrawPath(pen, path);
                        }
                        break;
                    }
                    default:
                    {
                        float bw = w * 0.52f;
                        float bh = h * 0.74f;
                        float bx = x + (w - bw) / 2f;
                        float by = y + h * 0.15f;
                        g.DrawRectangle(pen, bx, by, bw, bh);
                        g.DrawLine(pen, bx + bw * 0.28f, by - 2f, bx + bw * 0.72f, by - 2f);
                        break;
                    }
                }
            }
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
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
