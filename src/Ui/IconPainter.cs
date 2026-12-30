// Pil Göstergesi - the tray icon: either the lowest percentage, or one small bar per device.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal static class IconPainter
    {
        public static Icon Render(List<Device> live, string mode, bool light)
        {
            int size = SystemInformation.SmallIconSize.Width;
            if (size < 16) size = 16;

            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    if (live.Count == 0)
                    {
                        DrawText(g, "?", size, Color.Gray);
                    }
                    else if (mode == "bars")
                    {
                        DrawBars(g, live, size, light);
                    }
                    else
                    {
                        int min = 100;
                        foreach (Device d in live) { if (d.Level < min) min = d.Level; }
                        DrawText(g, min.ToString(), size, Theme.TrayTextColor(min, light));
                    }
                }

                IntPtr h = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    Native.DestroyIcon(h);
                }
            }
        }

        private static void DrawText(Graphics g, string text, int size, Color color)
        {
            float fs = size * (text.Length >= 3 ? 0.60f : 0.85f);
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                RectangleF rect = new RectangleF(0, 0, size, size);

                while (fs > 6f)
                {
                    using (Font f = new Font("Segoe UI", fs, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        SizeF m = g.MeasureString(text, f, new PointF(0, 0), sf);
                        if (m.Width <= size)
                        {
                            using (Brush b = new SolidBrush(color))
                            {
                                g.DrawString(text, f, b, rect, sf);
                            }
                            return;
                        }
                    }
                    fs -= 0.5f;
                }
            }
        }

        private static void DrawBars(Graphics g, List<Device> shown, int size, bool light)
        {
            int n = Math.Min(shown.Count, 4);
            int gap = Math.Max(1, size / 16);
            int margin = Math.Max(1, size / 16);
            int barW = (size - 2 * margin - gap * (n - 1)) / n;
            if (barW < 2) barW = 2;
            int totalW = barW * n + gap * (n - 1);
            int x0 = (size - totalW) / 2;
            int top = margin;
            int h = size - 2 * margin;
            Color track = light ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(90, 255, 255, 255);

            g.SmoothingMode = SmoothingMode.None;
            for (int i = 0; i < n; i++)
            {
                int x = x0 + i * (barW + gap);
                using (Brush tb = new SolidBrush(track))
                {
                    g.FillRectangle(tb, x, top, barW, h);
                }
                int fh = (int)Math.Round(h * shown[i].Level / 100.0);
                if (fh < 1) fh = 1;
                using (Brush fb = new SolidBrush(Theme.LevelColor(shown[i].Level)))
                {
                    g.FillRectangle(fb, x, top + h - fh, barW, fh);
                }
            }
        }
    }
}
