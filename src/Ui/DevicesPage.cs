// Pil Göstergesi - dashboard main page: a banner for the device to charge next, then one card per
// device (connected, not connected, hidden).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class DevicesPage : Page
    {
        private const int Pad = 28;
        private const int Gap = 14;
        private const int MinCardW = 262;
        private const int CardH = 170;
        private const int SmallH = 76;

        private readonly IAppHost host;
        private readonly AppModel model;

        public event Action<string> DeviceClicked;

        public DevicesPage(IAppHost host, Palette palette, float scale) : base(palette, scale)
        {
            this.host = host;
            model = host.Model;
        }

        private void Open(string id)
        {
            if (DeviceClicked != null) DeviceClicked(id);
        }

        protected override float Render(Graphics g, float width)
        {
            float x = Pad * s, w = width - 2 * Pad * s;
            float y = 22 * s;

            List<Device> visible = model.Visible();
            List<Device> offline = model.Offline();
            List<Device> hidden = model.Hidden();

            // header
            float addW = ButtonWidth(g, Loc.T("add_device"), true);
            Draw.Text(g, Loc.T("devices"), Draw.Bold(19f), p.Fg, new RectangleF(x - 3 * s, y, w - addW, 36 * s), StringAlignment.Near);
            string sub = model.Scanned ? Loc.T("connected_count", visible.Count) : Loc.T("scanning");
            Draw.Text(g, sub, Draw.Font(9.5f), p.Sub, new RectangleF(x, y + 36 * s, w - addW, 20 * s), StringAlignment.Near);
            PushButton(g, new RectangleF(x + w - addW, y + 10 * s, addW, 36 * s), "add", Loc.T("add_device"), "plus", Look.Normal,
                       delegate { host.OpenWizard(); });
            y += 74 * s;

            y = UpdateNotice(g, x, y, w);
            if (visible.Count == 0) y = Empty(g, x, y, w);
            else
            {
                Device next = NextToCharge(visible);
                if (next != null) y = Banner(g, next, visible, x, y, w);
                y = Cards(g, visible, x, y, w);
            }

            if (offline.Count > 0) y = SmallCards(g, Loc.T("section_offline"), offline, x, y, w);
            if (hidden.Count > 0) y = SmallCards(g, Loc.T("section_hidden"), hidden, x, y, w);
            return y + (Pad - Gap) * s;
        }

        // the connected device with the least charge that is not on charge already
        private static Device NextToCharge(List<Device> list)
        {
            Device low = null;
            foreach (Device d in list)
            {
                if (!d.HasLevel || d.Charging || d.Full) continue;
                if (low == null || d.Level < low.Level) low = d;
            }
            return low;
        }

        private bool IsLow(Device d)
        {
            return d.HasLevel && !d.Charging && !d.Full && d.Level <= model.Settings.ThresholdFor(d.Id);
        }

        private float UpdateNotice(Graphics g, float x, float y, float w)
        {
            UpdateState u = host.Update;
            if (!u.Offered) return y;

            RectangleF r = new RectangleF(x, y, w, 56 * s);
            Draw.Panel(g, r, p, s, Theme.Mix(p.Card, p.Accent, 0.12f), Theme.Mix(p.Border, p.Accent, 0.55f));

            bool failed = u.Phase == UpdatePhase.Failed;
            string text = failed ? Loc.T("update_failed_install") : Loc.T("update_available", u.Version);
            float used;
            if (u.Phase == UpdatePhase.Downloading)
            {
                used = Draw.Width(g, Loc.T("update_downloading"), Draw.Font(9.5f)) + 8 * s;
                Draw.Text(g, Loc.T("update_downloading"), Draw.Font(9.5f), p.Sub, new RectangleF(r.Right - used - 16 * s, y, used, r.Height), StringAlignment.Far);
            }
            else
            {
                string label = failed ? Loc.T("open_download") : Loc.T("update_install");
                used = ButtonWidth(g, label, false);
                PushButton(g, new RectangleF(r.Right - used - 12 * s, y + 11 * s, used, 34 * s), "update", label, null, Look.Primary, delegate
                {
                    if (failed) host.OpenLink(Updater.DownloadPage);
                    else host.InstallUpdate();
                });
            }
            Draw.Text(g, text, Draw.Bold(10f), p.Fg, new RectangleF(x + 18 * s, y, w - used - 44 * s, r.Height), StringAlignment.Near);
            return y + r.Height + Gap * s;
        }

        private float Banner(Graphics g, Device d, List<Device> all, float x, float y, float w)
        {
            RectangleF r = new RectangleF(x, y, w, 120 * s);
            bool low = IsLow(d) || d.Level <= 20;

            // one deep hue per state, so white text stays crisp on it
            Color from, to;
            if (low) { from = Color.FromArgb(178, 32, 72); to = Color.FromArgb(226, 72, 84); }
            else if (d.Level < 40) { from = Color.FromArgb(160, 84, 6); to = Color.FromArgb(198, 122, 14); }
            else { from = Color.FromArgb(58, 66, 184); to = Color.FromArgb(30, 122, 190); }
            Draw.FillGradient(g, r, 16 * s, from, to, 8f);

            bool chips = w > 520 * s;
            float chipW = 118 * s;

            // the device itself, large and faint, behind the figures
            GraphicsState state = g.Save();
            using (GraphicsPath clip = Draw.Round(r, 16 * s))
            {
                g.SetClip(clip, CombineMode.Intersect);
                float mark = 156 * s;
                float markX = r.Right - mark - (chips ? chipW + 34 * s : -26 * s);
                Icons.Paint(g, d.Kind, new RectangleF(markX, r.Y - 6 * s, mark, mark), Color.FromArgb(30, 255, 255, 255), -14f);
            }
            g.Restore(state);
            if (IsHover("banner")) Draw.Outline(g, r, 16 * s, Color.FromArgb(150, 255, 255, 255), 1.5f * s);

            RectangleF ring = new RectangleF(x + 20 * s, y + 18 * s, 84 * s, 84 * s);
            Draw.Ring(g, ring, 8 * s, d.Level, Color.White, Color.White, Color.FromArgb(62, 255, 255, 255), Grow);
            Draw.Text(g, AppModel.Percent(d), Draw.Bold(15f), Color.White, ring, StringAlignment.Center);

            float tx = x + 122 * s;
            float tw = w - 122 * s - (chips ? chipW + 34 * s : 16 * s);
            Draw.Text(g, Loc.T("hero_lowest"), Draw.Font(9f), Color.FromArgb(215, 255, 255, 255), new RectangleF(tx, y + 21 * s, tw, 20 * s), StringAlignment.Near);
            Draw.Text(g, model.Settings.DisplayName(d), Draw.Bold(16f), Color.White, new RectangleF(tx - 2 * s, y + 42 * s, tw, 34 * s), StringAlignment.Near);
            Draw.Text(g, model.Status(d), Draw.Font(9.5f), Color.FromArgb(228, 255, 255, 255), new RectangleF(tx, y + 78 * s, tw, 22 * s), StringAlignment.Near);

            if (chips)
            {
                int charging = 0, lows = 0;
                foreach (Device item in all)
                {
                    if (item.Charging) charging++;
                    if (IsLow(item)) lows++;
                }
                float cx = r.Right - chipW - 18 * s;
                Chip(g, new RectangleF(cx, y + 27 * s, chipW, 28 * s), "bolt", Loc.T("charging_count", charging));
                Chip(g, new RectangleF(cx, y + 65 * s, chipW, 28 * s), Kinds.Other, Loc.T("low_count", lows));
            }

            string id = d.Id;
            Clickable(r, "banner", delegate { Open(id); });
            return y + r.Height + Gap * s;
        }

        private void Chip(Graphics g, RectangleF r, string icon, string text)
        {
            Draw.FillRound(g, r, r.Height / 2, Color.FromArgb(54, 0, 0, 0));
            Icons.Paint(g, icon, new RectangleF(r.X + 12 * s, r.Y + 7 * s, 14 * s, 14 * s), Color.White);
            Draw.Text(g, text, Draw.Bold(9f), Color.White, new RectangleF(r.X + 32 * s, r.Y, r.Width - 36 * s, r.Height), StringAlignment.Near);
        }

        private int Columns(float w)
        {
            return Math.Max(1, (int)((w + Gap * s) / ((MinCardW + Gap) * s)));
        }

        private float Cards(Graphics g, List<Device> list, float x, float y, float w)
        {
            int cols = Columns(w);
            float cardW = (w - (cols - 1) * Gap * s) / cols;
            for (int i = 0; i < list.Count; i++)
            {
                RectangleF r = new RectangleF(x + (i % cols) * (cardW + Gap * s), y + (i / cols) * (CardH + Gap) * s, cardW, CardH * s);
                Card(g, list[i], r);
            }
            return y + (float)Math.Ceiling(list.Count / (double)cols) * (CardH + Gap) * s;
        }

        private void Card(Graphics g, Device d, RectangleF r)
        {
            string key = "card:" + d.Id;
            bool over = IsHover(key);
            if (over) r.Offset(0, -2 * s);

            bool dim = d.Stale || !d.HasLevel;
            bool charging = d.Charging || d.Full;
            Color color = Theme.State(p, d.Level, dim, IsLow(d), charging);
            Draw.Tinted(g, r, p, s, over ? p.CardHover : p.Card, over ? Theme.Mix(p.Border, color, 0.65f) : p.Border, color);

            RectangleF tile = new RectangleF(r.X + 16 * s, r.Y + 16 * s, 42 * s, 42 * s);
            Draw.FillRound(g, tile, 12 * s, Draw.Alpha(color, p.Light ? 34 : 44));
            Icons.Paint(g, d.Kind, new RectangleF(tile.X + 9 * s, tile.Y + 9 * s, 24 * s, 24 * s), color);

            float tx = r.X + 70 * s, tw = r.Width - 84 * s;
            Draw.Text(g, model.Settings.DisplayName(d), Draw.Bold(10.5f), p.Fg, new RectangleF(tx, r.Y + 17 * s, tw, 21 * s), StringAlignment.Near);
            Draw.Text(g, Loc.T(Kinds.LabelKey(d.Kind)), Draw.Font(8.5f), p.Sub, new RectangleF(tx, r.Y + 38 * s, tw, 18 * s), StringAlignment.Near);

            string percent = AppModel.Percent(d);
            float percentW = Draw.Width(g, percent, Draw.Bold(24f));
            Draw.Text(g, percent, Draw.Bold(24f), dim ? p.Sub : p.Fg, new RectangleF(r.X + 11 * s, r.Y + 68 * s, percentW + 8 * s, 46 * s), StringAlignment.Near);
            float after = r.X + 14 * s + percentW + 4 * s;
            if (d.Charging)
            {
                Icons.Paint(g, "bolt", new RectangleF(after, r.Y + 82 * s, 18 * s, 18 * s), p.Good);
                after += 22 * s;
            }

            float sparkX = Math.Max(after + 14 * s, r.X + r.Width * 0.47f);
            Spark(g, d, new RectangleF(sparkX, r.Y + 72 * s, r.Right - 18 * s - sparkX, 36 * s), color);

            Draw.Bar(g, new RectangleF(r.X + 16 * s, r.Y + 121 * s, r.Width - 32 * s, 8 * s), d.Level, color, p, Grow);
            Draw.Text(g, model.Status(d), Draw.Font(8.5f), IsLow(d) ? p.Danger : p.Sub,
                      new RectangleF(r.X + 14 * s, r.Y + 137 * s, r.Width - 28 * s, 20 * s), StringAlignment.Near);

            string id = d.Id;
            Clickable(r, key, delegate { Open(id); });
        }

        // the last 24 hours as a small line over a soft fill; a pause in the readings stays a gap
        private void Spark(Graphics g, Device d, RectangleF r, Color color)
        {
            if (r.Width < 40 * s) return;
            TimeSpan day = TimeSpan.FromHours(24);
            List<Sample> samples = model.History.Get(d.Id, day);
            if (samples.Count < 2) return;

            int min = 100, max = 0;
            foreach (Sample one in samples)
            {
                min = Math.Min(min, one.Level);
                max = Math.Max(max, one.Level);
            }
            // stretch the range that was used, but never make a 1 % step look like a cliff
            int spread = Math.Max(20, max - min);
            float middle = (max + min) / 2f;
            float lo = middle - spread / 2f;

            long to = Clock.NowUnix(), from = samples[0].T;
            if (to - from < 3600) from = to - 3600;

            using (Pen pen = new Pen(color, 2f * s))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                List<PointF> run = new List<PointF>();
                for (int i = 0; i < samples.Count; i++)
                {
                    float px = r.X + r.Width * (samples[i].T - from) / (float)(to - from);
                    float py = r.Bottom - r.Height * (samples[i].Level - lo) / spread;
                    run.Add(new PointF(Math.Min(px, r.Right), py));
                    bool ends = i + 1 >= samples.Count || samples[i + 1].T - samples[i].T > History.GapSeconds;
                    if (!ends) continue;
                    if (run.Count > 1)
                    {
                        float floor = r.Bottom + 6 * s;
                        if (run[run.Count - 1].X - run[0].X >= 1)
                        {
                            List<PointF> shape = new List<PointF>(run);
                            shape.Add(new PointF(run[run.Count - 1].X, floor));
                            shape.Add(new PointF(run[0].X, floor));
                            RectangleF area = new RectangleF(r.X, r.Y, r.Width, r.Height + 6 * s);
                            using (LinearGradientBrush fill = Draw.Gradient(area, Draw.Alpha(color, 66), Draw.Alpha(color, 0), 90f))
                            {
                                g.FillPolygon(fill, shape.ToArray());
                            }
                        }
                        g.DrawLines(pen, run.ToArray());
                    }
                    if (i == samples.Count - 1)
                    {
                        PointF end = run[run.Count - 1];
                        using (SolidBrush dot = new SolidBrush(color))
                        {
                            g.FillEllipse(dot, end.X - 3 * s, end.Y - 3 * s, 6 * s, 6 * s);
                        }
                    }
                    run.Clear();
                }
            }
        }

        private float SmallCards(Graphics g, string title, List<Device> list, float x, float y, float w)
        {
            y += 8 * s;
            Draw.Text(g, title, Draw.Bold(10.5f), p.Sub, new RectangleF(x - 1 * s, y, w, 24 * s), StringAlignment.Near);
            y += 34 * s;
            int cols = Columns(w);
            float cardW = (w - (cols - 1) * Gap * s) / cols;
            for (int i = 0; i < list.Count; i++)
            {
                Device d = list[i];
                RectangleF r = new RectangleF(x + (i % cols) * (cardW + Gap * s), y + (i / cols) * (SmallH + Gap) * s, cardW, SmallH * s);
                string key = "small:" + d.Id;
                bool over = IsHover(key);
                Draw.FillRound(g, r, 14 * s, over ? p.CardHover : p.Side);
                Draw.Outline(g, r, 14 * s, over ? p.Accent : p.Border, 1f);

                RectangleF tile = new RectangleF(r.X + 16 * s, r.Y + 18 * s, 40 * s, 40 * s);
                Draw.FillRound(g, tile, 11 * s, p.Track);
                Icons.Paint(g, d.Kind, new RectangleF(tile.X + 9 * s, tile.Y + 9 * s, 22 * s, 22 * s), p.Sub);

                string percent = AppModel.Percent(d);
                float percentW = Draw.Width(g, percent, Draw.Bold(12f)) + 6 * s;
                Draw.Text(g, percent, Draw.Bold(12f), p.Sub, new RectangleF(r.Right - percentW - 12 * s, r.Y + 16 * s, percentW, 24 * s), StringAlignment.Far);
                Draw.Text(g, model.Settings.DisplayName(d), Draw.Bold(10f), p.Fg, new RectangleF(r.X + 68 * s, r.Y + 18 * s, r.Width - 80 * s - percentW, 20 * s), StringAlignment.Near);
                Draw.Text(g, model.Status(d), Draw.Font(8.5f), p.Sub, new RectangleF(r.X + 68 * s, r.Y + 39 * s, r.Width - 78 * s, 20 * s), StringAlignment.Near);

                string id = d.Id;
                Clickable(r, key, delegate { Open(id); });
            }
            return y + (float)Math.Ceiling(list.Count / (double)cols) * (SmallH + Gap) * s;
        }

        private float Empty(Graphics g, float x, float y, float w)
        {
            RectangleF r = new RectangleF(x, y, w, 250 * s);
            Draw.Panel(g, r, p, s, p.Card, p.Border);
            RectangleF tile = new RectangleF(x + (w - 66 * s) / 2, y + 30 * s, 66 * s, 66 * s);
            Draw.FillRound(g, tile, 18 * s, Draw.Alpha(p.Accent, 34));
            Icons.Paint(g, Kinds.Other, new RectangleF(tile.X + 15 * s, tile.Y + 15 * s, 36 * s, 36 * s), p.Accent);
            string text = model.Scanned ? Loc.T("none_found") : Loc.T("scanning");
            Draw.Paragraph(g, text, Draw.Font(10f), p.Sub, x + w * 0.14f, y + 112 * s, w * 0.72f, StringAlignment.Center);
            if (model.Scanned)
            {
                float bw = ButtonWidth(g, Loc.T("add_device"), true) + 12 * s;
                PushButton(g, new RectangleF(x + (w - bw) / 2, y + 190 * s, bw, 38 * s), "add2", Loc.T("add_device"), "plus", Look.Primary,
                           delegate { host.OpenWizard(); });
            }
            return y + r.Height + Gap * s;
        }
    }
}
