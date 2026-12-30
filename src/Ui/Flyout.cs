// Pil Göstergesi - the small panel next to the tray (left click on the icon).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class Flyout : Form
    {
        private const int Head = 52;
        private const int RowH = 58;
        private const int Gap = 8;
        private const int Foot = 52;
        private const int EmptyH = 100;
        private const int NoticeH = 48;

        private readonly IAppHost host;
        private readonly AppModel model;
        private readonly float s;
        private readonly Timer fade = new Timer();
        private readonly Timer spin = new Timer();      // turns the refresh icon while reading
        private Palette p;
        private View view;

        public event Action<string> DeviceClicked;
        public event Action DashboardClicked;
        public event Action SettingsClicked;

        public Flyout(IAppHost host)
        {
            this.host = host;
            model = host.Model;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            using (Graphics g = CreateGraphics())
            {
                s = g.DpiX / 96f;
            }
            Width = (int)(344 * s);
            Height = (int)(200 * s);
            Padding = new Padding(1);

            fade.Interval = 15;
            fade.Tick += delegate
            {
                double next = Opacity + 0.14;
                if (next >= 1) fade.Stop();
                Opacity = Math.Min(1, next);
            };
            spin.Interval = 30;
            spin.Tick += delegate
            {
                if (!host.Busy) spin.Stop();
                if (view != null) view.Invalidate();
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW: not listed in Alt+Tab
                cp.ClassStyle |= 0x20000;    // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int round = 2;   // Windows 11 rounded corners
                Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                fade.Dispose();
                spin.Dispose();
            }
            base.Dispose(disposing);
        }

        public void RefreshData()
        {
            Palette now = Theme.Get(model.Settings.Theme);
            if (view != null && now.Light != p.Light)   // Windows switched between light and dark
            {
                Controls.Remove(view);
                view.Dispose();
                view = null;
            }
            if (view == null)
            {
                p = now;
                BackColor = p.Border;    // shows as the 1 px frame
                view = new View(this, p, s);
                view.Dock = DockStyle.Fill;
                Controls.Add(view);
            }
            int count = model.Visible().Count;
            int units = Head + Foot + (count == 0 ? EmptyH : count * RowH + Gap) + (host.Update.Offered ? NoticeH : 0);
            int room = Screen.PrimaryScreen.WorkingArea.Height - (int)(40 * s);
            int oldBottom = Bottom;
            Height = Math.Min(room, (int)(units * s) + 2);
            if (Visible) Top = oldBottom - Height;
            if (host.Busy) spin.Start();
            view.Invalidate();
        }

        public void ShowNearTray()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int margin = (int)(12 * s);
            Location = new Point(wa.Right - Width - margin, wa.Bottom - Height - margin);
            Opacity = 0;
            Show();
            fade.Start();
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        private class View : Page
        {
            private readonly Flyout owner;
            private readonly AppModel model;

            public View(Flyout owner, Palette palette, float scale) : base(palette, scale)
            {
                this.owner = owner;
                model = owner.model;
                BackColor = p.Card;
            }

            protected override float FooterHeight
            {
                get { return (Foot + (owner.host.Update.Offered ? NoticeH : 0)) * s; }
            }

            protected override string TipFor(string key)
            {
                if (key == "refresh") return Loc.T("refresh_now");
                if (key == "settings") return Loc.T("settings");
                return "";
            }

            protected override float Render(Graphics g, float width)
            {
                float pad = 14 * s;
                Icons.Logo(g, new RectangleF(pad, 14 * s, 24 * s, 24 * s));
                Draw.Text(g, Loc.T("battery_status"), Draw.Bold(11f), p.Fg, new RectangleF(pad + 31 * s, 12 * s, width - 2 * pad - 31 * s, 28 * s), StringAlignment.Near);
                Draw.Text(g, model.Scanned ? Loc.Ago(model.LastScan) : "", Draw.Font(8.5f), p.Sub, new RectangleF(pad, 12 * s, width - 2 * pad, 28 * s), StringAlignment.Far);

                float y = Head * s;
                List<Device> items = model.Visible();
                if (items.Count == 0)
                {
                    string text = model.Scanned ? Loc.T("none_found") : Loc.T("scanning");
                    Draw.Paragraph(g, text, Draw.Font(9.5f), p.Sub, pad, y + 10 * s, width - 2 * pad, StringAlignment.Center);
                    return y + EmptyH * s;
                }

                foreach (Device d in items)
                {
                    Device one = d;
                    string key = "row:" + d.Id;
                    RectangleF r = new RectangleF(6 * s, y + 1 * s, width - 12 * s, (RowH - 2) * s);
                    if (IsHover(key)) Draw.FillRound(g, r, Draw.Control * s, p.CardHover);

                    bool dim = d.Stale || !d.HasLevel;
                    bool low = !dim && !d.Charging && !d.Full && d.Level <= model.Settings.ThresholdFor(d.Id);
                    Color color = Theme.State(p, d.Level, dim, low, d.Charging || d.Full);
                    float middle = r.Y + r.Height / 2;

                    RectangleF tile = new RectangleF(r.X + 8 * s, middle - 18 * s, 36 * s, 36 * s);
                    Draw.FillRound(g, tile, 10 * s, Draw.Alpha(color, p.Light ? 34 : 44));
                    Icons.Paint(g, d.Kind, new RectangleF(tile.X + 8 * s, tile.Y + 8 * s, 20 * s, 20 * s), color);

                    float end = r.Right - 10 * s, percentW = 50 * s;
                    Draw.Text(g, AppModel.Percent(d), Draw.Bold(11.5f), dim ? p.Sub : low ? p.Danger : p.Fg,
                              new RectangleF(end - percentW, middle - 12 * s, percentW + 2 * s, 24 * s), StringAlignment.Far);
                    RectangleF cell = new RectangleF(end - percentW - 8 * s - 40 * s, middle - 9 * s, 40 * s, 18 * s);
                    Draw.Battery(g, cell, d.Level, color, p, s, Grow);
                    float textEnd = cell.X - 10 * s;
                    if (d.Charging)
                    {
                        Icons.Paint(g, "bolt", new RectangleF(cell.X - 17 * s, middle - 6 * s, 12 * s, 12 * s), p.Good);
                        textEnd -= 14 * s;
                    }

                    float x = r.X + 54 * s;
                    Draw.Text(g, model.Settings.DisplayName(d), Draw.Bold(9.75f), p.Fg, new RectangleF(x - 2 * s, middle - 19 * s, textEnd - x, 19 * s), StringAlignment.Near);
                    Draw.Text(g, model.Status(d), Draw.Font(8.5f), low ? p.Danger : p.Sub, new RectangleF(x - 2 * s, middle + 1 * s, textEnd - x, 17 * s), StringAlignment.Near);

                    Clickable(r, key, delegate { if (owner.DeviceClicked != null) owner.DeviceClicked(one.Id); });
                    y += RowH * s;
                }
                return y + Gap * s;
            }

            protected override void RenderFooter(Graphics g, RectangleF area)
            {
                using (SolidBrush b = new SolidBrush(p.Bg))
                {
                    g.FillRectangle(b, area);
                }
                Draw.Line(g, p.Border, 0, area.Y, area.Width, area.Y);
                float y = area.Y;

                UpdateState u = owner.host.Update;
                if (u.Offered)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Mix(p.Bg, p.Accent, 0.13f)))
                    {
                        g.FillRectangle(b, 0, y + 1, area.Width, NoticeH * s - 1);
                    }
                    string label = u.Phase == UpdatePhase.Failed ? Loc.T("open_download") : Loc.T("update_install");
                    float bw = ButtonWidth(g, label, false);
                    string text = u.Phase == UpdatePhase.Downloading ? Loc.T("update_downloading")
                                : u.Phase == UpdatePhase.Failed ? Loc.T("update_failed_install") : Loc.T("update_available", u.Version);
                    Draw.Text(g, text, Draw.Bold(9.5f), p.Fg, new RectangleF(14 * s, y, area.Width - bw - 30 * s, NoticeH * s), StringAlignment.Near);
                    if (u.Phase != UpdatePhase.Downloading)
                    {
                        PushButton(g, new RectangleF(area.Width - 10 * s - bw, y + 8 * s, bw, 32 * s), "update", label, null, Look.Primary, delegate
                        {
                            if (owner.host.Update.Phase == UpdatePhase.Failed) owner.host.OpenLink(Updater.DownloadPage);
                            else owner.host.InstallUpdate();
                        });
                    }
                    y += NoticeH * s;
                    Draw.Line(g, p.Border, 0, y, area.Width, y);
                }

                float top = y + 9 * s, side = 34 * s;
                float right = area.Width - 10 * s;
                IconButton(g, new RectangleF(right - side, top, side, side), "settings", "gear", 0f,
                           delegate { if (owner.SettingsClicked != null) owner.SettingsClicked(); });
                float angle = owner.host.Busy ? (Environment.TickCount & int.MaxValue) / 3 % 360 : 0;
                IconButton(g, new RectangleF(right - 2 * side - 8 * s, top, side, side), "refresh", "refresh", angle,
                           delegate { owner.host.RefreshNow(); });
                PushButton(g, new RectangleF(10 * s, top, right - 2 * side - 16 * s - 10 * s, side), "open", Loc.T("open_dashboard"), "grid", Look.Normal,
                           delegate { if (owner.DashboardClicked != null) owner.DashboardClicked(); });
            }
        }
    }
}
