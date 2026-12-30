// Pil Göstergesi - set-up wizard for a device that is not supported out of the box.
// It only LISTENS to the input reports for 30 seconds while the user turns the device off and on,
// then offers the bytes that look like a battery level. Nothing is written to the device. Keyboard and
// mouse input collections are never opened.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class Wizard : Form
    {
        private readonly Palette p;
        private readonly View view;

        public static List<HidCol> Listenable(List<HidCol> cols)
        {
            return cols.FindAll(delegate (HidCol c)
            {
                if (c.InLen <= 0) return false;
                return !(c.UsagePage == 0x01 && (c.Usage == 0x02 || c.Usage == 0x06 || c.Usage == 0x07));
            });
        }

        public Wizard(IAppHost host, List<HidCol> cols)
        {
            p = Theme.Get(host.Model.Settings.Theme);
            float s;
            using (Graphics g = CreateGraphics())
            {
                s = g.DpiX / 96f;
            }
            AutoScaleMode = AutoScaleMode.None;
            Text = Loc.T("add_device");
            Font = Draw.Font(9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size((int)(540 * s), Math.Min((int)(640 * s), screen.Height - (int)(60 * s)));
            BackColor = p.Bg;
            Icon icon = Draw.AppIcon();
            if (icon != null) Icon = icon;

            view = new View(this, host, Group(Listenable(cols)), p, s);
            view.Dock = DockStyle.Fill;
            Controls.Add(view);
        }

        // one entry per USB device, with all of its collections
        private static List<Target> Group(List<HidCol> cols)
        {
            List<Target> list = new List<Target>();
            foreach (HidCol c in cols)
            {
                Target t = list.Find(delegate (Target x) { return x.Vid == c.Vid && x.Pid == c.Pid; });
                if (t == null)
                {
                    t = new Target();
                    t.Vid = c.Vid;
                    t.Pid = c.Pid;
                    list.Add(t);
                }
                if (t.Product.Length == 0) t.Product = c.Product;
                t.Cols.Add(c);
            }
            list.Sort(delegate (Target a, Target b) { return string.Compare(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Draw.TitleBar(this, p, p.Bg);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            view.StopListening();
            base.OnFormClosed(e);
        }

        private class Target
        {
            public ushort Vid, Pid;
            public string Product = "";
            public List<HidCol> Cols = new List<HidCol>();

            public override string ToString()
            {
                return (Product.Length > 0 ? Product : "HID") + "   (" + Vid.ToString("X4") + ":" + Pid.ToString("X4") + ")";
            }
        }

        private enum Step { Choose, Listen, Pick }

        private class View : Page
        {
            private const int Seconds = 30;
            private static readonly string[] KindList = new string[] { Kinds.Mouse, Kinds.Keyboard, Kinds.Headphones, Kinds.Gamepad, Kinds.Other };

            private readonly Form owner;
            private readonly IAppHost host;
            private readonly List<Target> targets;
            private readonly TextBox nameBox, levelBox;

            private Step step = Step.Choose;
            private Target target;
            private string deviceName = "";
            private int kind;
            private int knownLevel;

            private readonly List<HidChannel> channels = new List<HidChannel>();
            private readonly List<HidCol> listening = new List<HidCol>();
            private readonly List<CalFrame> frames = new List<CalFrame>();
            private readonly Timer tick = new Timer();
            private readonly Stopwatch watch = new Stopwatch();

            private List<CalFrame> heard = new List<CalFrame>();
            private List<Candidate> found = new List<Candidate>();
            private int picked;

            public View(Form owner, IAppHost host, List<Target> targets, Palette palette, float scale) : base(palette, scale)
            {
                this.owner = owner;
                this.host = host;
                this.targets = targets;
                nameBox = NewTextBox("", 40);
                levelBox = NewTextBox("", 3);
                levelBox.KeyPress += delegate (object o, KeyPressEventArgs e)
                {
                    if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true;
                };
                tick.Interval = 100;
                tick.Tick += delegate
                {
                    if (watch.Elapsed.TotalSeconds >= Seconds) Finish();
                    else Invalidate();
                };
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) tick.Dispose();
                base.Dispose(disposing);
            }

            protected override float FooterHeight { get { return 70 * s; } }

            private void Go(Step next)
            {
                step = next;
                nameBox.Visible = false;
                levelBox.Visible = false;
                Focus();
                ScrollToTop();
            }

            // ---- drawing
            protected override float Render(Graphics g, float width)
            {
                float x = 24 * s, w = width - 48 * s;
                float y = 20 * s;

                // step dots
                float dot = x;
                for (int i = 0; i < 3; i++)
                {
                    float len = (i == (int)step ? 28 : 8) * s;
                    RectangleF r = new RectangleF(dot, y, len, 8 * s);
                    if (i == (int)step) Draw.FillGradient(g, r, 4 * s, p.Accent, p.Accent2, 0f);
                    else Draw.FillRound(g, r, 4 * s, i < (int)step ? Draw.Alpha(p.Accent, 140) : p.Track);
                    dot += len + 7 * s;
                }
                y += 24 * s;

                if (step == Step.Choose) return Choose(g, x, y, w);
                if (step == Step.Listen) return Listen(g, x, y, w);
                return Pick(g, x, y, w);
            }

            private float Head(Graphics g, float x, float y, float w, string title, string note)
            {
                y += Draw.Paragraph(g, title, Draw.Bold(15f), p.Fg, x - 3 * s, y, w, StringAlignment.Near) + 4 * s;
                y += Draw.Paragraph(g, note, Draw.Font(9.5f), p.Sub, x - 1 * s, y, w, StringAlignment.Near) + 14 * s;
                return y;
            }

            private float Choose(Graphics g, float x, float y, float w)
            {
                y = Head(g, x, y, w, Loc.T("wiz_choose"), Loc.T("wiz_choose_note"));

                if (targets.Count == 0)
                {
                    y += Draw.Paragraph(g, Loc.T("wiz_devices_empty"), Draw.Font(10f), p.Danger, x, y, w, StringAlignment.Near) + 16 * s;
                }
                foreach (Target t in targets)
                {
                    Target one = t;
                    bool selected = t == target;
                    string key = "target:" + t.Vid + ":" + t.Pid;
                    RectangleF r = new RectangleF(x, y, w, 54 * s);
                    Draw.FillRound(g, r, 12 * s, selected ? Draw.Alpha(p.Accent, 30) : IsHover(key) ? p.CardHover : p.Card);
                    Draw.Outline(g, r, 12 * s, selected ? p.Accent : p.Border, selected ? 1.6f * s : 1f);
                    Icons.Paint(g, Kinds.Classify(t.Product), new RectangleF(r.X + 16 * s, r.Y + 16 * s, 22 * s, 22 * s), selected ? p.Accent : p.Sub);
                    Draw.Text(g, t.Product.Length > 0 ? t.Product : "HID", Draw.Bold(10f), p.Fg, new RectangleF(r.X + 48 * s, r.Y + 7 * s, w - 90 * s, 22 * s), StringAlignment.Near);
                    Draw.Text(g, t.Vid.ToString("X4") + ":" + t.Pid.ToString("X4"), Draw.Font(8.5f), p.Sub, new RectangleF(r.X + 48 * s, r.Y + 29 * s, w - 90 * s, 18 * s), StringAlignment.Near);
                    if (selected) Icons.Paint(g, "check", new RectangleF(r.Right - 34 * s, r.Y + 17 * s, 20 * s, 20 * s), p.Accent);
                    Clickable(r, key, delegate { PickTarget(one); });
                    y += 62 * s;
                }

                y += 8 * s;
                Draw.Text(g, Loc.T("name"), Draw.Font(10f), p.Fg, new RectangleF(x - 1 * s, y, 150 * s, 34 * s), StringAlignment.Near);
                Field(g, new RectangleF(x + 110 * s, y, w - 110 * s, 34 * s), nameBox);
                y += 46 * s;

                Draw.Text(g, Loc.T("wiz_kind"), Draw.Font(10f), p.Fg, new RectangleF(x - 1 * s, y, 100 * s, 32 * s), StringAlignment.Near);
                y += 36 * s;
                string[] names = new string[KindList.Length];
                for (int i = 0; i < KindList.Length; i++) names[i] = Loc.T(Kinds.LabelKey(KindList[i]));
                Choice(g, x, y, "kind", names, kind, delegate (int i) { kind = i; Invalidate(); });
                y += 46 * s;

                Draw.Text(g, Loc.T("wiz_known_level"), Draw.Font(10f), p.Fg, new RectangleF(x - 1 * s, y, w - 90 * s, 34 * s), StringAlignment.Near);
                Field(g, new RectangleF(x + w - 76 * s, y, 76 * s, 34 * s), levelBox);
                return y + 50 * s;
            }

            private float Listen(Graphics g, float x, float y, float w)
            {
                y = Head(g, x, y, w, Loc.T("wiz_listen"), Loc.T("wiz_listen_note"));
                double passed = Math.Min(Seconds, watch.Elapsed.TotalSeconds);
                int left = (int)Math.Ceiling(Seconds - passed);
                int count;
                lock (frames) count = frames.Count;

                RectangleF ring = new RectangleF(x + (w - 180 * s) / 2, y + 10 * s, 180 * s, 180 * s);
                Draw.Ring(g, ring, 12 * s, (int)Math.Round(100 * (Seconds - passed) / Seconds), p.Accent, p.Accent2, p.Track, 1f);
                Draw.Text(g, left.ToString(), Draw.Bold(36f), p.Fg, ring, StringAlignment.Center);
                Draw.Paragraph(g, Loc.T("wiz_counter", left, count), Draw.Font(10f), p.Sub, x, ring.Bottom + 18 * s, w, StringAlignment.Center);
                return ring.Bottom + 56 * s;
            }

            private float Pick(Graphics g, float x, float y, float w)
            {
                if (found.Count == 0)
                {
                    RectangleF tile = new RectangleF(x, y + 4 * s, 60 * s, 60 * s);
                    Draw.FillRound(g, tile, 16 * s, Draw.Alpha(p.Danger, 34));
                    Icons.Paint(g, Kinds.Other, new RectangleF(tile.X + 14 * s, tile.Y + 14 * s, 32 * s, 32 * s), p.Danger);
                    return Head(g, x, y + 80 * s, w, Loc.T("wiz_nothing"), heard.Count == 0 ? Loc.T("wiz_nothing_silent") : Loc.T("wiz_nothing_note"));
                }

                y = Head(g, x, y, w, Loc.T("wiz_pick"), Loc.T("wiz_pick_note"));
                for (int i = 0; i < found.Count; i++)
                {
                    int index = i;
                    Candidate c = found[i];
                    string key = "candidate:" + i;
                    bool selected = i == picked;
                    RectangleF r = new RectangleF(x, y, w, 58 * s);
                    Draw.FillRound(g, r, 12 * s, selected ? Draw.Alpha(p.Accent, 30) : IsHover(key) ? p.CardHover : p.Card);
                    Draw.Outline(g, r, 12 * s, selected ? p.Accent : p.Border, selected ? 1.6f * s : 1f);
                    Draw.Text(g, c.Level + "%", Draw.Bold(17f), p.Fg, new RectangleF(r.X + 12 * s, r.Y, 96 * s, r.Height), StringAlignment.Near);
                    Draw.Text(g, Loc.T("wiz_candidate_detail", c.ReportId.ToString("X2"), c.Index, listening[c.Col].UsagePage.ToString("X4")), Draw.Font(9f), p.Sub,
                              new RectangleF(r.X + 112 * s, r.Y, w - 150 * s, r.Height), StringAlignment.Near);
                    if (selected) Icons.Paint(g, "check", new RectangleF(r.Right - 34 * s, r.Y + 19 * s, 20 * s, 20 * s), p.Accent);
                    Clickable(r, key, delegate { picked = index; Invalidate(); });
                    y += 66 * s;
                }
                return y + 8 * s;
            }

            protected override void RenderFooter(Graphics g, RectangleF area)
            {
                using (Pen sep = new Pen(p.Border))
                {
                    g.DrawLine(sep, 0, area.Y, area.Width, area.Y);
                }
                float y = area.Y + 16 * s, h = 38 * s;
                float right = area.Width - 24 * s;

                if (step == Step.Choose)
                {
                    right = Foot(g, right, y, h, "start", Loc.T("wiz_start"), null, Look.Primary, delegate { StartListening(); });
                }
                else if (step == Step.Listen)
                {
                    Foot(g, right, y, h, "stop", Loc.T("wiz_stop"), null, Look.Normal, delegate { Finish(); });
                }
                else
                {
                    if (found.Count > 0) right = Foot(g, right, y, h, "save", Loc.T("wiz_save"), "check", Look.Primary, delegate { Save(found[picked]); });
                    right = Foot(g, right, y, h, "again", Loc.T("wiz_again"), "refresh", found.Count > 0 ? Look.Normal : Look.Primary, delegate { Go(Step.Choose); });
                    Foot(g, right, y, h, "report", Loc.T("wiz_copy_report"), "copy", Look.Quiet, delegate { CopyReport(); });
                }
            }

            // a footer button that ends at `right`; returns where the next one to the left ends
            private float Foot(Graphics g, float right, float y, float h, string key, string text, string icon, Look look, MethodInvoker click)
            {
                float w = Math.Max(look == Look.Primary ? 120 * s : 0, ButtonWidth(g, text, icon != null));
                PushButton(g, new RectangleF(right - w, y, w, h), key, text, icon, look, click);
                return right - w - 8 * s;
            }

            // ---- actions
            private void PickTarget(Target t)
            {
                target = t;
                nameBox.Text = t.Product;
                kind = Math.Max(0, Array.IndexOf(KindList, Kinds.Classify(t.Product)));
                Invalidate();
            }

            private void StartListening()
            {
                if (target == null)
                {
                    MessageBox.Show(Loc.T("wiz_pick_first"), Loc.T("app_name"));
                    return;
                }
                deviceName = nameBox.Text.Trim().Length > 0 ? nameBox.Text.Trim() : target.ToString();
                if (!int.TryParse(levelBox.Text, out knownLevel) || knownLevel > 100 || knownLevel < 0) knownLevel = 0;

                lock (frames) frames.Clear();
                listening.Clear();
                foreach (HidCol c in target.Cols)
                {
                    int index = listening.Count;
                    HidChannel ch = HidChannel.Open(c, true, false, new Action<byte[]>(delegate (byte[] f)
                    {
                        lock (frames)
                        {
                            if (frames.Count < 4000) frames.Add(new CalFrame(index, f));
                        }
                    }));
                    if (ch == null) continue;   // Windows keeps some collections for itself
                    channels.Add(ch);
                    listening.Add(c);
                }
                watch.Reset();
                watch.Start();
                if (channels.Count == 0)
                {
                    Finish();
                    return;
                }
                Go(Step.Listen);
                tick.Start();
            }

            public void StopListening()
            {
                tick.Stop();
                foreach (HidChannel ch in channels) ch.Dispose();
                channels.Clear();
            }

            private void Finish()
            {
                StopListening();
                lock (frames) heard = new List<CalFrame>(frames);
                found = Calibration.Find(heard, knownLevel);
                picked = 0;
                Go(Step.Pick);
            }

            private void Save(Candidate c)
            {
                HidCol col = listening[c.Col];
                CustomDef d = new CustomDef();
                d.Name = deviceName;
                d.Kind = KindList[kind];
                d.Vid = col.Vid;
                d.Pid = col.Pid;
                d.UsagePage = col.UsagePage;
                d.Usage = col.Usage;
                d.ReportId = c.ReportId;
                d.Index = c.Index;
                d.ScaleMax = c.ScaleMax;
                Settings settings = host.Model.Settings;
                settings.Custom.RemoveAll(delegate (CustomDef x) { return x.Vid == d.Vid && x.Pid == d.Pid; });
                settings.Custom.Add(d);
                settings.Save();
                host.RefreshNow();
                MessageBox.Show(Loc.T("wiz_saved"), Loc.T("app_name"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                owner.Close();
            }

            // interfaces and the distinct reports heard, to send to the developer
            private void CopyReport()
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Device: " + target);
                sb.AppendLine("Known level: " + knownLevel);
                foreach (HidCol c in target.Cols) sb.AppendLine((listening.Contains(c) ? "  [listened] " : "  [no access] ") + c.Describe());
                HashSet<string> seen = new HashSet<string>();
                foreach (CalFrame f in heard)
                {
                    string text = "  col" + f.Col + "  " + BitConverter.ToString(f.Data);
                    if (seen.Add(text)) sb.AppendLine(text);
                    if (seen.Count >= 200) break;
                }
                try
                {
                    Clipboard.SetText(sb.ToString());
                    MessageBox.Show(Loc.T("copied"), Loc.T("app_name"));
                }
                catch { }
            }
        }
    }
}
