// Pil Göstergesi - battery history chart. Green while charging, accent colour while in use, a dashed
// line where the alert starts; a pause in the readings (app closed, device off) stays a gap.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace PilGostergesi
{
    internal static class Chart
    {
        public static void Paint(Graphics g, RectangleF plot, List<Sample> samples, TimeSpan range, int mark, Palette p, float s, PointF mouse, float grow)
        {
            if (plot.Width < 40 || plot.Height < 40) return;
            long to = Clock.NowUnix();
            long from = to - (long)range.TotalSeconds;
            bool days = range.TotalHours > 48;
            CultureInfo culture = Loc.Culture;   // day names follow the app's language, not only Windows'

            using (Pen grid = new Pen(p.Track))
            {
                for (int v = 0; v <= 100; v += 25)
                {
                    float gy = plot.Bottom - plot.Height * v / 100f;
                    g.DrawLine(grid, plot.Left, gy, plot.Right, gy);
                    Draw.Text(g, v.ToString(), Draw.Font(8f), p.Sub, new RectangleF(plot.Left - 40 * s, gy - 9 * s, 34 * s, 18 * s), StringAlignment.Far);
                }

                // time labels: every 6 hours, or every day
                DateTime t = DateTime.Now;
                t = days ? t.Date : t.Date.AddHours(t.Hour - t.Hour % 6);
                for (int i = 0; i < 9; i++)
                {
                    long u = Clock.ToUnix(t.ToUniversalTime());
                    if (u < from) break;
                    float x = plot.Left + plot.Width * (u - from) / (float)(to - from);
                    string label = days ? t.ToString("ddd", culture) : t.ToString("HH:mm");
                    Draw.Text(g, label, Draw.Font(8f), p.Sub, new RectangleF(x - 30 * s, plot.Bottom + 6 * s, 60 * s, 18 * s), StringAlignment.Center);
                    t = days ? t.AddDays(-1) : t.AddHours(-6);
                }
            }

            // where the low battery alert starts
            using (Pen alert = new Pen(Draw.Alpha(p.Danger, 150), 1f))
            {
                alert.DashStyle = DashStyle.Dash;
                float ay = plot.Bottom - plot.Height * mark / 100f;
                g.DrawLine(alert, plot.Left, ay, plot.Right, ay);
            }

            if (samples.Count == 0)
            {
                Draw.Text(g, Loc.T("no_history"), Draw.Font(9.5f), p.Sub, plot, StringAlignment.Center);
                return;
            }

            PointF[] at = new PointF[samples.Count];
            for (int i = 0; i < samples.Count; i++)
            {
                float x = plot.Left + plot.Width * Math.Max(0, samples[i].T - from) / (float)(to - from);
                float y = plot.Bottom - plot.Height * samples[i].Level / 100f * grow;
                at[i] = new PointF(Math.Min(x, plot.Right), y);
            }

            Color good = p.Good;

            // soft area under each unbroken run
            int start = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                bool ends = i + 1 >= samples.Count || samples[i + 1].T - samples[i].T > History.GapSeconds;
                if (!ends) continue;
                if (i > start && at[i].X - at[start].X >= 1)
                {
                    List<PointF> shape = new List<PointF>();
                    shape.Add(new PointF(at[start].X, plot.Bottom));
                    for (int k = start; k <= i; k++) shape.Add(at[k]);
                    shape.Add(new PointF(at[i].X, plot.Bottom));
                    using (LinearGradientBrush fill = Draw.Gradient(plot, Draw.Alpha(p.Accent, 80), Draw.Alpha(p.Accent, 0), 90f))
                    {
                        g.FillPolygon(fill, shape.ToArray());
                    }
                }
                start = i + 1;
            }

            using (Pen use = new Pen(p.Accent, 2.2f * s))
            using (Pen charge = new Pen(good, 2.2f * s))
            {
                use.StartCap = use.EndCap = LineCap.Round;
                charge.StartCap = charge.EndCap = LineCap.Round;
                use.LineJoin = LineJoin.Round;
                charge.LineJoin = LineJoin.Round;
                // one polyline per stretch of the same colour, so the joins stay smooth
                List<PointF> line = new List<PointF>();
                bool green = false;
                for (int i = 0; i < samples.Count; i++)
                {
                    bool joined = i + 1 < samples.Count && samples[i + 1].T - samples[i].T <= History.GapSeconds;
                    bool next = joined && (samples[i].Charging || samples[i + 1].Charging);
                    if (line.Count > 0 && (!joined || next != green))
                    {
                        line.Add(at[i]);
                        g.DrawLines(green ? charge : use, line.ToArray());
                        line.Clear();
                    }
                    if (joined)
                    {
                        line.Add(at[i]);
                        green = next;
                    }
                    bool lonely = !joined && (i == 0 || samples[i].T - samples[i - 1].T > History.GapSeconds);
                    if (lonely || i == samples.Count - 1) Dot(g, at[i], samples[i].Charging ? good : p.Accent, s);
                }
            }

            // the value under the mouse
            if (mouse.X < plot.Left || mouse.X > plot.Right || mouse.Y < plot.Top || mouse.Y > plot.Bottom) return;
            int best = -1;
            float distance = 24 * s;
            for (int i = 0; i < samples.Count; i++)
            {
                float d = Math.Abs(at[i].X - mouse.X);
                if (d < distance)
                {
                    distance = d;
                    best = i;
                }
            }
            if (best < 0) return;

            using (Pen guide = new Pen(Draw.Alpha(p.Sub, 130)))
            {
                guide.DashStyle = DashStyle.Dash;
                g.DrawLine(guide, at[best].X, plot.Top, at[best].X, plot.Bottom);
            }
            Sample one = samples[best];
            Color color = one.Charging ? good : p.Accent;
            Dot(g, at[best], color, s);

            DateTime time = one.Time;
            string text = time.ToString(days ? "ddd HH:mm" : "HH:mm", culture) + "   " + one.Level + "%";
            if (one.Charging) text += "   " + Loc.T("status_charging");
            float w = Draw.Width(g, text, Draw.Bold(9f)) + 20 * s;
            float bx = at[best].X + 10 * s;
            if (bx + w > plot.Right) bx = at[best].X - w - 10 * s;
            float by = Math.Max(plot.Top, at[best].Y - 36 * s);
            RectangleF tip = new RectangleF(bx, by, w, 28 * s);
            Draw.FillRound(g, tip, 8 * s, p.Light ? Color.FromArgb(30, 34, 46) : Color.FromArgb(240, 243, 250));
            Draw.Text(g, text, Draw.Bold(9f), p.Light ? Color.White : Color.FromArgb(20, 24, 33), tip, StringAlignment.Center);
        }

        private static void Dot(Graphics g, PointF at, Color color, float s)
        {
            using (SolidBrush halo = new SolidBrush(Draw.Alpha(color, 60)))
            using (SolidBrush core = new SolidBrush(color))
            {
                g.FillEllipse(halo, at.X - 7 * s, at.Y - 7 * s, 14 * s, 14 * s);
                g.FillEllipse(core, at.X - 3.5f * s, at.Y - 3.5f * s, 7 * s, 7 * s);
            }
        }
    }
}
