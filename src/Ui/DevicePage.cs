// Pil Göstergesi - dashboard page for one device: gauge, figures, history chart and its options.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class DevicePage : Page
    {
        private const int Pad = 28;

        private readonly IAppHost host;
        private readonly AppModel model;
        private readonly string id;
        private readonly TextBox nameBox;
        private TimeSpan range = TimeSpan.FromHours(24);
        private RectangleF chartArea;

        public event Action Back;

        public DevicePage(IAppHost host, Palette palette, float scale, string deviceId) : base(palette, scale)
        {
            this.host = host;
            model = host.Model;
            id = deviceId;

            Device d = model.Find(id);
            nameBox = NewTextBox(d != null ? model.Settings.DisplayName(d) : "", 40);
            nameBox.Leave += delegate { CommitName(); };
            nameBox.KeyDown += delegate (object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitName();
                }
            };
        }

        public void SetRange(TimeSpan window)
        {
            range = window;
            Invalidate();
        }

        public void CommitName()
        {
            Device d = model.Find(id);
            if (d == null) return;
            string text = nameBox.Text.Trim();
            if (text == model.Settings.DisplayName(d)) return;
            if (text.Length == 0 || text == d.Name)
            {
                model.Settings.Names.Remove(id);
                nameBox.Text = d.Name;
            }
            else model.Settings.Names[id] = text;
            model.Settings.Save();
            host.SettingsChanged(false);
        }

        private void GoBack()
        {
            CommitName();
            if (Back != null) Back();
        }

        private void SetThreshold(int value)
        {
            value = Math.Max(1, Math.Min(90, value));
            model.Settings.Thresholds[id] = value;
            model.Settings.Save();
            Invalidate();
        }

        private void Forget()
        {
            if (MessageBox.Show(Loc.T("forget_confirm"), Loc.T("app_name"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            model.Forget(id);
            host.SettingsChanged(false);
            if (Back != null) Back();
        }

        protected override bool FollowsMouse(PointF at)
        {
            return chartArea.Contains(at);
        }

        protected override float Render(Graphics g, float width)
        {
            float x = Pad * s, w = width - 2 * Pad * s;
            float y = 16 * s;
            Device d = model.Find(id);

            float backW = ButtonWidth(g, Loc.T("devices"), true);
            PushButton(g, new RectangleF(x - 10 * s, y, backW, 34 * s), "back", Loc.T("devices"), "back", Look.Quiet, delegate { GoBack(); });
            y += 44 * s;
            if (d == null)
            {
                nameBox.Visible = false;
                return y;
            }

            y = Hero(g, d, x, y, w);
            y = Figures(g, d, x, y, w);
            y = History(g, x, y, w);
            y = Options(g, d, x, y, w);
            return y + Pad * s;
        }

        private float Hero(Graphics g, Device d, float x, float y, float w)
        {
            RectangleF r = new RectangleF(x, y, w, 164 * s);
            bool low = d.HasLevel && d.Present && !d.Charging && !d.Full && d.Level <= model.Settings.ThresholdFor(id);
            Color color = Theme.State(p, d.Level, !d.HasLevel || d.Stale || !d.Present, low, d.Charging || d.Full);
            Draw.Tinted(g, r, p, s, p.Card, p.Border, color);

            RectangleF ring = new RectangleF(x + 20 * s, y + 18 * s, 128 * s, 128 * s);
            Draw.Ring(g, ring, 11 * s, d.Level, color, Theme.Shine(p, color), p.Track, Grow);
            Draw.Text(g, AppModel.Percent(d), Draw.Bold(23f), d.Present && !d.Stale ? p.Fg : p.Sub, ring, StringAlignment.Center);
            if (d.Charging) Icons.Paint(g, "bolt", new RectangleF(ring.X + 54 * s, ring.Y + 92 * s, 20 * s, 20 * s), p.Good);

            float tx = x + 172 * s, tw = w - 190 * s;
            Icons.Paint(g, d.Kind, new RectangleF(tx, y + 28 * s, 18 * s, 18 * s), p.Sub);
            Draw.Text(g, Loc.T(Kinds.LabelKey(d.Kind)), Draw.Font(9.5f), p.Sub, new RectangleF(tx + 24 * s, y + 26 * s, tw - 24 * s, 22 * s), StringAlignment.Near);
            Draw.Text(g, model.Settings.DisplayName(d), Draw.Bold(18f), p.Fg, new RectangleF(tx - 3 * s, y + 51 * s, tw, 38 * s), StringAlignment.Near);

            Color tint = !d.Present || d.Stale || !d.HasLevel ? p.Sub : color;
            string status = low ? Loc.T("alert_title") : !d.Present || !d.HasLevel || d.Charging || d.Full || d.Stale ? model.Status(d) : Loc.T("status_ok");
            float pill = Math.Min(tw, Draw.Width(g, status, Draw.Bold(9f)) + 34 * s);
            RectangleF chip = new RectangleF(tx, y + 98 * s, pill, 28 * s);
            Draw.FillRound(g, chip, 14 * s, Draw.Alpha(tint, 32));
            using (SolidBrush dot = new SolidBrush(tint))
            {
                g.FillEllipse(dot, chip.X + 11 * s, chip.Y + 10.5f * s, 7 * s, 7 * s);
            }
            Draw.Text(g, status, Draw.Bold(9f), tint, new RectangleF(chip.X + 22 * s, chip.Y, chip.Width - 26 * s, chip.Height), StringAlignment.Near);
            if (d.Approx) Draw.Text(g, Loc.T("status_approx"), Draw.Font(8.5f), p.Sub, new RectangleF(tx, y + 132 * s, tw, 20 * s), StringAlignment.Near);

            return y + r.Height + 12 * s;
        }

        private float Figures(Graphics g, Device d, float x, float y, float w)
        {
            List<Sample> all = model.History.All(id);
            double? left = model.HoursLeft(d);
            double? rate = Estimator.DrainPerHour(all);
            DateTime? charged = Estimator.LastCharged(all);

            string[] labels = new string[] { Loc.T("stat_left"), Loc.T("stat_rate"), Loc.T("stat_charged"), Loc.T("stat_read") };
            string[] values = new string[]
            {
                left.HasValue ? "≈ " + Loc.Duration(left.Value) : d.HasLevel && d.Level >= 100 ? Loc.T("status_full") : "—",
                rate.HasValue ? Loc.T("per_hour", rate.Value.ToString("0.0", Loc.Culture)) : "—",
                d.Charging || d.Full ? Loc.T("now") : charged.HasValue ? Loc.Ago(charged.Value) : "—",
                Loc.Ago(d.ReadAt)
            };

            int cols = w >= 600 * s ? 4 : 2;
            float tile = (w - (cols - 1) * 12 * s) / cols;
            for (int i = 0; i < 4; i++)
            {
                RectangleF r = new RectangleF(x + (i % cols) * (tile + 12 * s), y + (i / cols) * 82 * s, tile, 70 * s);
                Draw.Panel(g, r, p, s, p.Card, p.Border);
                Draw.Text(g, labels[i], Draw.Font(8.5f), p.Sub, new RectangleF(r.X + 12 * s, r.Y + 11 * s, r.Width - 18 * s, 18 * s), StringAlignment.Near);
                Draw.Text(g, values[i], Draw.Bold(12.5f), p.Fg, new RectangleF(r.X + 11 * s, r.Y + 32 * s, r.Width - 16 * s, 28 * s), StringAlignment.Near);
            }
            y += (4 / cols) * 82 * s;
            if (!left.HasValue && !rate.HasValue && d.Present && d.Level < 100)
            {
                Draw.Text(g, Loc.T("estimate_later"), Draw.Font(8.5f), p.Sub, new RectangleF(x + 2 * s, y - 8 * s, w, 20 * s), StringAlignment.Near);
                y += 16 * s;
            }
            return y;
        }

        private float History(Graphics g, float x, float y, float w)
        {
            RectangleF r = new RectangleF(x, y, w, 290 * s);
            Draw.Panel(g, r, p, s, p.Card, p.Border);
            Draw.Text(g, Loc.T("history"), Draw.Bold(11f), p.Fg, new RectangleF(x + 16 * s, y + 14 * s, w / 2, 30 * s), StringAlignment.Near);

            string[] ranges = new string[] { Loc.T("range_day"), Loc.T("range_week") };
            float cw = ChoiceWidth(g, ranges);
            Choice(g, x + w - cw - 14 * s, y + 13 * s, "range", ranges, range.TotalHours <= 24 ? 0 : 1,
                   delegate (int i) { SetRange(i == 0 ? TimeSpan.FromHours(24) : TimeSpan.FromDays(7)); });

            chartArea = new RectangleF(x + 52 * s, y + 62 * s, w - 74 * s, 188 * s);
            Chart.Paint(g, chartArea, model.History.Get(id, range), range, model.Settings.ThresholdFor(id), p, s, Mouse, Grow);
            return y + r.Height + 12 * s;
        }

        private float Options(Graphics g, Device d, float x, float y, float w)
        {
            // a connected device would come straight back; only remembered or taught devices can be removed
            bool canForget = !d.Present || id.StartsWith("custom:", StringComparison.Ordinal);
            float height = (canForget ? 226 : 172) * s;
            RectangleF r = new RectangleF(x, y, w, height);
            Draw.Panel(g, r, p, s, p.Card, p.Border);
            float right = x + w - 16 * s;

            float line = y + 12 * s;
            Draw.Text(g, Loc.T("name"), Draw.Font(10f), p.Fg, new RectangleF(x + 16 * s, line, 160 * s, 34 * s), StringAlignment.Near);
            float boxW = Math.Min(280 * s, w - 190 * s);
            Field(g, new RectangleF(right - boxW, line, boxW, 34 * s), nameBox);
            line += 52 * s;

            Divider(g, x, line - 9 * s, w);
            Draw.Text(g, Loc.T("alert_below"), Draw.Font(10f), p.Fg, new RectangleF(x + 16 * s, line, w - 160 * s, 32 * s), StringAlignment.Near);
            int threshold = model.Settings.ThresholdFor(id);
            Stepper(g, right, line, "threshold", threshold + "%", delegate { SetThreshold(Down(model.Settings.ThresholdFor(id))); },
                    delegate { SetThreshold(Up(model.Settings.ThresholdFor(id))); });
            line += 52 * s;

            Divider(g, x, line - 9 * s, w);
            bool isHidden = model.Settings.IsHidden(d);
            Draw.Text(g, Loc.T("hide_device"), Draw.Font(10f), p.Fg, new RectangleF(x + 16 * s, line, w - 90 * s, 32 * s), StringAlignment.Near);
            Switch(g, right, line + 16 * s, "hide", isHidden, delegate
            {
                Device now = model.Find(id);
                if (now == null) return;
                model.SetHidden(now, !model.Settings.IsHidden(now));
                host.SettingsChanged(false);
            });
            line += 52 * s;

            if (canForget)
            {
                Divider(g, x, line - 9 * s, w);
                float fw = ButtonWidth(g, Loc.T("forget_device"), true);
                PushButton(g, new RectangleF(x + 16 * s, line, fw, 34 * s), "forget", Loc.T("forget_device"), "trash", Look.Danger, delegate { Forget(); });
            }
            return y + height;
        }

        // the stepper moves in fives, but a value typed in an older settings file stays reachable
        private static int Down(int value) { return value % 5 == 0 ? value - 5 : value - value % 5; }
        private static int Up(int value) { return value - value % 5 + 5; }

        private void Divider(Graphics g, float x, float y, float w)
        {
            using (Pen pen = new Pen(p.Border))
            {
                g.DrawLine(pen, x + 16 * s, y, x + w - 16 * s, y);
            }
        }
    }
}
