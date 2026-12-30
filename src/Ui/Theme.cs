// Pil Göstergesi - colours, fonts and the drawing helpers shared by every window.
// Deep slate surfaces (white in the light theme) with colour taken from the charge itself:
// green is fine, amber is getting low, red needs charging.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PilGostergesi
{
    internal class Palette
    {
        public bool Light;
        public Color Bg, Side, Card, CardHover, Border, Fg, Sub, Track, Field, Accent, Accent2, Button, OnAccent, Danger, Good, Warn;
    }

    internal static class Theme
    {
        public static bool TaskbarLight() { return ReadFlag("SystemUsesLightTheme"); }
        public static bool AppsLight() { return ReadFlag("AppsUseLightTheme"); }

        private static bool ReadFlag(string name)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k == null) return false;
                    object v = k.GetValue(name);
                    return (v is int) && ((int)v == 1);
                }
            }
            catch { return false; }
        }

        public static Palette Get(string setting)
        {
            bool light = setting == "light" || (setting != "dark" && AppsLight());
            Palette p = new Palette();
            p.Light = light;
            p.Bg = light ? Color.FromArgb(242, 244, 250) : Color.FromArgb(16, 18, 26);
            p.Side = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(12, 14, 20);
            p.Card = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(25, 28, 39);
            p.CardHover = light ? Color.FromArgb(246, 248, 254) : Color.FromArgb(32, 36, 50);
            p.Border = light ? Color.FromArgb(223, 228, 240) : Color.FromArgb(41, 46, 64);
            p.Fg = light ? Color.FromArgb(21, 26, 40) : Color.FromArgb(241, 243, 250);
            p.Sub = light ? Color.FromArgb(91, 101, 128) : Color.FromArgb(148, 156, 182);
            p.Track = light ? Color.FromArgb(230, 234, 245) : Color.FromArgb(43, 48, 66);
            p.Field = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(19, 22, 31);
            p.Accent = light ? Color.FromArgb(67, 87, 224) : Color.FromArgb(122, 146, 255);
            p.Accent2 = light ? Color.FromArgb(8, 137, 178) : Color.FromArgb(45, 206, 232);
            p.Button = light ? Color.FromArgb(67, 87, 224) : Color.FromArgb(84, 104, 238);
            p.OnAccent = Color.White;
            p.Danger = light ? Color.FromArgb(205, 38, 68) : Color.FromArgb(255, 107, 124);
            p.Good = light ? Color.FromArgb(10, 138, 88) : Color.FromArgb(56, 217, 146);
            p.Warn = light ? Color.FromArgb(176, 103, 4) : Color.FromArgb(250, 186, 68);
            return p;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        // The one rule for colour in the windows: what the battery is doing.
        public static Color State(Palette p, int level, bool dim, bool low, bool charging)
        {
            if (dim || level < 0) return Mix(p.Sub, p.Card, 0.25f);
            if (charging) return p.Good;
            if (low || level <= 20) return p.Danger;
            if (level < 40) return p.Warn;
            return p.Good;
        }

        // the other end of the gradient that goes with a State colour
        public static Color Shine(Palette p, Color state)
        {
            return Mix(state, Color.White, p.Light ? 0.18f : 0.28f);
        }

        // tray icon bars (the taskbar has its own colours)
        public static Color LevelColor(int level)
        {
            if (level < 0) return Color.FromArgb(138, 147, 166);
            if (level <= 20) return Color.FromArgb(239, 68, 68);
            if (level < 40) return Color.FromArgb(245, 158, 11);
            return Color.FromArgb(34, 197, 94);
        }

        public static Color TrayTextColor(int level, bool light)
        {
            if (level <= 20) return light ? Color.FromArgb(200, 30, 30) : Color.FromArgb(255, 95, 95);
            if (level < 40) return light ? Color.FromArgb(170, 100, 0) : Color.FromArgb(255, 176, 0);
            return light ? Color.Black : Color.White;
        }
    }

    internal static class Draw
    {
        public const float Control = 9f;      // corner of buttons, fields, segments

        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        // fonts live as long as the program: one object per size and weight
        public static Font Font(float points) { return Cached("Segoe UI", points); }
        public static Font Bold(float points) { return Cached("Segoe UI Semibold", points); }

        private static Font Cached(string family, float points)
        {
            string key = family + "|" + points;
            Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(family, points);
            return f;
        }

        public static void Quality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static Color Alpha(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            GraphicsPath gp = new GraphicsPath();
            if (d <= 0)
            {
                gp.AddRectangle(r);
                return gp;
            }
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static void FillRound(Graphics g, RectangleF r, float radius, Color fill)
        {
            using (GraphicsPath gp = Round(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillPath(b, gp);
            }
        }

        public static LinearGradientBrush Gradient(RectangleF r, Color from, Color to, float angle)
        {
            // one pixel larger than the shape, so the colours do not wrap around at the edges
            RectangleF area = new RectangleF(r.X - 1, r.Y - 1, Math.Max(1, r.Width) + 2, Math.Max(1, r.Height) + 2);
            LinearGradientBrush b = new LinearGradientBrush(area, from, to, angle);
            b.WrapMode = WrapMode.TileFlipXY;
            return b;
        }

        public static void FillGradient(Graphics g, RectangleF r, float radius, Color from, Color to, float angle)
        {
            using (GraphicsPath gp = Round(r, radius))
            using (LinearGradientBrush b = Gradient(r, from, to, angle))
            {
                g.FillPath(b, gp);
            }
        }

        public static void Outline(Graphics g, RectangleF r, float radius, Color color, float width)
        {
            using (GraphicsPath gp = Round(r, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, gp);
            }
        }

        // the standard surface: soft shadow on the light theme, hairline border on both
        public static void Panel(Graphics g, RectangleF r, Palette p, float s, Color fill, Color border)
        {
            if (p.Light)
            {
                for (int i = 3; i >= 1; i--)
                {
                    RectangleF shadow = new RectangleF(r.X - i * s, r.Y - i * s + 3 * s, r.Width + 2 * i * s, r.Height + 2 * i * s);
                    FillRound(g, shadow, (14 + i) * s, Color.FromArgb(5, 30, 41, 82));
                }
            }
            FillRound(g, r, 14 * s, fill);
            Outline(g, r, 14 * s, border, 1f);
        }

        // a panel with a breath of colour along its top edge
        public static void Tinted(Graphics g, RectangleF r, Palette p, float s, Color fill, Color border, Color tint)
        {
            Panel(g, r, p, s, fill, border);
            RectangleF top = new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, Math.Min(r.Height - 2, 112 * s));
            GraphicsState state = g.Save();
            using (GraphicsPath clip = Round(new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), 13 * s))
            {
                g.SetClip(clip, CombineMode.Intersect);
                using (LinearGradientBrush b = Gradient(top, Alpha(tint, p.Light ? 26 : 34), Alpha(tint, 0), 90f))
                {
                    g.FillRectangle(b, top);
                }
            }
            g.Restore(state);
        }

        public static void Line(Graphics g, Color color, float x1, float y1, float x2, float y2)
        {
            using (Pen pen = new Pen(color))
            {
                g.DrawLine(pen, x1, y1, x2, y2);
            }
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF r, StringAlignment horizontal)
        {
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = horizontal;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                // a centred text that does not fit would be cut on both sides: start it at the left instead
                if (horizontal == StringAlignment.Center && g.MeasureString(text, font).Width > r.Width) sf.Alignment = StringAlignment.Near;
                g.DrawString(text, font, b, r, sf);
            }
        }

        public static float Width(Graphics g, string text, Font font)
        {
            return g.MeasureString(text, font).Width;
        }

        // wrapped text; returns the height it took
        public static float Paragraph(Graphics g, string text, Font font, Color color, float x, float y, float width, StringAlignment horizontal)
        {
            int w = Math.Max(20, (int)width);
            float height = (float)Math.Ceiling(g.MeasureString(text, font, w).Height) + 4;
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = horizontal;
                g.DrawString(text, font, b, new RectangleF(x, y, w, height), sf);
            }
            return height;
        }

        // horizontal charge bar in one state colour
        public static void Bar(Graphics g, RectangleF r, int level, Color state, Palette p, float grow)
        {
            FillRound(g, r, r.Height / 2, p.Track);
            if (level <= 0) return;
            float w = Math.Max(r.Height, r.Width * Math.Min(100, level) / 100f * grow);
            FillGradient(g, new RectangleF(r.X, r.Y, w, r.Height), r.Height / 2, state, Theme.Shine(p, state), 0f);
        }

        // A small battery: shell, terminal and charge.
        public static void Battery(Graphics g, RectangleF r, int level, Color fill, Palette p, float s, float grow)
        {
            float terminal = Math.Max(2.5f * s, r.Height * 0.13f);
            RectangleF body = new RectangleF(r.X, r.Y, r.Width - terminal - 1.5f * s, r.Height);
            Color shell = Theme.Mix(p.Sub, p.Card, 0.25f);
            float corner = Math.Max(3 * s, r.Height * 0.28f);
            Outline(g, body, corner, shell, 1.4f * s);
            FillRound(g, new RectangleF(body.Right + 1.5f * s, r.Y + r.Height * 0.3f, terminal, r.Height * 0.4f), 1.5f * s, shell);

            float gap = Math.Max(2.5f * s, r.Height * 0.15f);
            RectangleF inside = new RectangleF(body.X + gap, body.Y + gap, body.Width - 2 * gap, body.Height - 2 * gap);
            float w = level <= 0 ? 0 : Math.Max(2 * s, inside.Width * Math.Min(100, level) / 100f * grow);
            if (w > 0) FillRound(g, new RectangleF(inside.X, inside.Y, w, inside.Height), Math.Max(1.5f * s, corner - gap), fill);
        }

        // circular charge gauge; the text in the middle is drawn by the caller
        public static void Ring(Graphics g, RectangleF r, float thickness, int level, Color from, Color to, Color track, float grow)
        {
            RectangleF a = new RectangleF(r.X + thickness / 2, r.Y + thickness / 2, r.Width - thickness, r.Height - thickness);
            using (Pen back = new Pen(track, thickness))
            {
                g.DrawEllipse(back, a);
            }
            float sweep = 360f * Math.Max(0, Math.Min(100, level)) / 100f * grow;
            if (sweep < 0.5f) return;
            using (Pen glow = new Pen(Alpha(from, 40), thickness * 1.9f))
            {
                glow.StartCap = LineCap.Round;
                glow.EndCap = LineCap.Round;
                g.DrawArc(glow, a, -90, sweep);
            }
            using (LinearGradientBrush b = Gradient(r, from, to, 60f))
            using (Pen arc = new Pen(b, thickness))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, a, -90, sweep);
            }
        }

        // dark title bar (Windows 10/11) in the window's own colours (Windows 11)
        public static void TitleBar(Form form, Palette p, Color caption)
        {
            try
            {
                int dark = p.Light ? 0 : 1;
                Native.DwmSetWindowAttribute(form.Handle, 20, ref dark, 4);
                int back = caption.R | (caption.G << 8) | (caption.B << 16);
                Native.DwmSetWindowAttribute(form.Handle, 35, ref back, 4);
                int text = p.Fg.R | (p.Fg.G << 8) | (p.Fg.B << 16);
                Native.DwmSetWindowAttribute(form.Handle, 36, ref text, 4);
            }
            catch { }
        }

        public static Icon AppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { return null; }
        }
    }
}
