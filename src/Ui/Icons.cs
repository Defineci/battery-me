// Pil Göstergesi - the app's own line icons, drawn on a 24 x 24 grid so they stay sharp at any
// size and do not depend on an icon font being installed.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PilGostergesi
{
    internal static class Icons
    {
        public static void Paint(Graphics g, string name, RectangleF r, Color color)
        {
            Paint(g, name, r, color, 0f);
        }

        public static void Paint(Graphics g, string name, RectangleF r, Color color, float angle)
        {
            GraphicsState state = g.Save();
            float k = Math.Min(r.Width, r.Height) / 24f;
            g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
            if (angle != 0f) g.RotateTransform(angle);
            g.ScaleTransform(k, k);
            g.TranslateTransform(-12, -12);
            using (Pen pen = new Pen(color, 1.8f))
            using (SolidBrush fill = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (name)
                {
                    case Kinds.Headphones:
                        g.DrawArc(pen, 4, 4, 16, 17, 180, 180);
                        g.DrawLine(pen, 4, 12.5f, 4, 14);
                        g.DrawLine(pen, 20, 12.5f, 20, 14);
                        RoundLine(g, pen, new RectangleF(3.5f, 13.5f, 4.5f, 7), 2f);
                        RoundLine(g, pen, new RectangleF(16, 13.5f, 4.5f, 7), 2f);
                        break;
                    case Kinds.Mouse:
                        RoundLine(g, pen, new RectangleF(6, 2.5f, 12, 19), 6f);
                        g.DrawLine(pen, 12, 6.5f, 12, 10);
                        break;
                    case Kinds.Keyboard:
                        RoundLine(g, pen, new RectangleF(2, 5.5f, 20, 13), 3f);
                        for (int i = 0; i < 4; i++) g.FillEllipse(fill, 5.2f + i * 4.2f, 8.6f, 2, 2);
                        g.DrawLine(pen, 8, 14.8f, 16, 14.8f);
                        break;
                    case Kinds.Gamepad:
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddBezier(7.5f, 6.5f, 4.5f, 6.5f, 3.5f, 9, 2.8f, 13);
                            gp.AddBezier(2.8f, 13, 1.8f, 19, 5, 20.5f, 8.6f, 16.2f);
                            gp.AddLine(8.6f, 16.2f, 15.4f, 16.2f);
                            gp.AddBezier(15.4f, 16.2f, 19, 20.5f, 22.2f, 19, 21.2f, 13);
                            gp.AddBezier(21.2f, 13, 20.5f, 9, 19.5f, 6.5f, 16.5f, 6.5f);
                            gp.CloseFigure();
                            g.DrawPath(pen, gp);
                        }
                        g.DrawLine(pen, 6.8f, 11.2f, 10.2f, 11.2f);
                        g.DrawLine(pen, 8.5f, 9.5f, 8.5f, 12.9f);
                        g.FillEllipse(fill, 14.2f, 11, 2.2f, 2.2f);
                        g.FillEllipse(fill, 16.6f, 9, 2.2f, 2.2f);
                        break;
                    case "grid":
                        RoundLine(g, pen, new RectangleF(3.5f, 3.5f, 7, 7), 2f);
                        RoundLine(g, pen, new RectangleF(13.5f, 3.5f, 7, 7), 2f);
                        RoundLine(g, pen, new RectangleF(3.5f, 13.5f, 7, 7), 2f);
                        RoundLine(g, pen, new RectangleF(13.5f, 13.5f, 7, 7), 2f);
                        break;
                    case "gear":
                        g.DrawPolygon(pen, Gear(8, 9.6f, 7.3f));
                        g.DrawEllipse(pen, 8.9f, 8.9f, 6.2f, 6.2f);
                        break;
                    case "plus":
                        g.DrawLine(pen, 12, 5, 12, 19);
                        g.DrawLine(pen, 5, 12, 19, 12);
                        break;
                    case "minus":
                        g.DrawLine(pen, 5, 12, 19, 12);
                        break;
                    case "refresh":    // two arrows chasing each other round one circle
                        using (GraphicsPath upper = new GraphicsPath())
                        using (GraphicsPath lower = new GraphicsPath())
                        {
                            upper.AddArc(3.5f, 3.5f, 17, 17, 180, 135);
                            upper.AddLine(18.01f, 5.99f, 20.5f, 8.4f);
                            lower.AddArc(3.5f, 3.5f, 17, 17, 0, 135);
                            lower.AddLine(5.99f, 18.01f, 3.5f, 15.6f);
                            g.DrawPath(pen, upper);
                            g.DrawPath(pen, lower);
                        }
                        g.DrawLines(pen, new PointF[] { new PointF(20.5f, 3.4f), new PointF(20.5f, 8.4f), new PointF(15.5f, 8.4f) });
                        g.DrawLines(pen, new PointF[] { new PointF(3.5f, 20.6f), new PointF(3.5f, 15.6f), new PointF(8.5f, 15.6f) });
                        break;
                    case "bolt":
                        g.FillPolygon(fill, new PointF[] { new PointF(14, 2), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 22), new PointF(19, 10.5f), new PointF(13, 10.5f) });
                        break;
                    case "back":
                        g.DrawLines(pen, new PointF[] { new PointF(14.5f, 6), new PointF(8.5f, 12), new PointF(14.5f, 18) });
                        break;
                    case "check":
                        g.DrawLines(pen, new PointF[] { new PointF(5, 12.5f), new PointF(10, 17.5f), new PointF(19, 7) });
                        break;
                    case "trash":
                        g.DrawLine(pen, 4, 6.5f, 20, 6.5f);
                        g.DrawLines(pen, new PointF[] { new PointF(9, 6.5f), new PointF(9.5f, 3.5f), new PointF(14.5f, 3.5f), new PointF(15, 6.5f) });
                        g.DrawLines(pen, new PointF[] { new PointF(6, 6.5f), new PointF(7, 20.5f), new PointF(17, 20.5f), new PointF(18, 6.5f) });
                        break;
                    case "copy":
                        RoundLine(g, pen, new RectangleF(8.5f, 8.5f, 12, 12), 2.5f);
                        g.DrawLines(pen, new PointF[] { new PointF(5, 15), new PointF(3.5f, 15), new PointF(3.5f, 3.5f), new PointF(15, 3.5f), new PointF(15, 5) });
                        break;
                    case "link":
                        g.DrawLines(pen, new PointF[] { new PointF(10, 5), new PointF(5, 5), new PointF(5, 19), new PointF(19, 19), new PointF(19, 14) });
                        g.DrawLine(pen, 11, 13, 19.5f, 4.5f);
                        g.DrawLines(pen, new PointF[] { new PointF(14, 4.5f), new PointF(19.5f, 4.5f), new PointF(19.5f, 10) });
                        break;
                    default:   // "other": a battery
                        RoundLine(g, pen, new RectangleF(2.5f, 7, 17, 10), 2.5f);
                        g.DrawLine(pen, 22, 10.5f, 22, 13.5f);
                        g.FillRectangle(fill, 5.5f, 10, 7, 4);
                        break;
                }
            }
            g.Restore(state);
        }

        // the outline of a cog wheel centred on the 24 x 24 grid
        private static PointF[] Gear(int teeth, float outer, float inner)
        {
            PointF[] at = new PointF[teeth * 4];
            double step = 2 * Math.PI / teeth;
            double[] angle = new double[] { -0.34, -0.19, 0.19, 0.34 };    // root, tip, tip, root
            for (int i = 0; i < teeth; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    double a = i * step + angle[k] * step / 0.785;
                    float radius = k == 1 || k == 2 ? outer : inner;
                    at[i * 4 + k] = new PointF(12 + radius * (float)Math.Cos(a), 12 + radius * (float)Math.Sin(a));
                }
            }
            return at;
        }

        private static void RoundLine(Graphics g, Pen pen, RectangleF r, float radius)
        {
            using (GraphicsPath gp = Draw.Round(r, radius))
            {
                g.DrawPath(pen, gp);
            }
        }

        // the app's mark: the same drawing as assets/pil.ico
        public static void Logo(Graphics g, RectangleF r)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 24f, r.Height / 24f);
            Draw.FillGradient(g, new RectangleF(0, 0, 24, 24), 6f, Color.FromArgb(99, 102, 241), Color.FromArgb(6, 182, 212), 45f);
            Draw.FillRound(g, new RectangleF(9.5f, 3.6f, 5, 3), 1f, Color.White);
            Draw.FillRound(g, new RectangleF(6.5f, 5.4f, 11, 15.2f), 2.6f, Color.White);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(79, 70, 229)))
            {
                g.FillPolygon(b, new PointF[] { new PointF(13.3f, 7.8f), new PointF(8.8f, 13.8f), new PointF(11.5f, 13.8f), new PointF(10.7f, 18.4f), new PointF(15.2f, 12.2f), new PointF(12.5f, 12.2f) });
            }
            g.Restore(state);
        }
    }
}
