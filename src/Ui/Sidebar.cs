// Pil Göstergesi - the navigation column of the main window.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class Sidebar : Page
    {
        public const int Wide = 212;

        private readonly IAppHost host;
        private readonly Timer spin = new Timer();
        private float angle;

        public string Current = "devices";
        public event Action<string> Chosen;       // "devices" or "settings"

        public Sidebar(IAppHost host, Palette palette, float scale) : base(palette, scale)
        {
            this.host = host;
            BackColor = p.Side;
            spin.Interval = 30;
            spin.Tick += delegate
            {
                if (!host.Busy) spin.Stop();
                angle = (angle + 12) % 360;
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) spin.Dispose();
            base.Dispose(disposing);
        }

        public void RefreshData()
        {
            if (host.Busy) spin.Start();
            Invalidate();
        }

        private void Choose(string what)
        {
            if (Chosen != null) Chosen(what);
        }

        protected override float Render(Graphics g, float width)
        {
            float w = width - 24 * s;
            using (Pen edge = new Pen(p.Border))
            {
                g.DrawLine(edge, width - 1, 0, width - 1, ClientSize.Height);
            }

            Icons.Logo(g, new RectangleF(18 * s, 20 * s, 38 * s, 38 * s));
            Draw.Text(g, Loc.T("app_name"), Draw.Bold(11f), p.Fg, new RectangleF(62 * s, 20 * s, width - 66 * s, 21 * s), StringAlignment.Near);
            Draw.Text(g, "v" + TrayApp.Version, Draw.Font(8f), p.Sub, new RectangleF(63 * s, 41 * s, width - 66 * s, 17 * s), StringAlignment.Near);

            Item(g, 84, "devices", "grid", Loc.T("devices"), Current != "settings", delegate { Choose("devices"); });
            Item(g, 130, "settings", "gear", Loc.T("settings"), Current == "settings", delegate { Choose("settings"); });
            Item(g, 176, "wizard", "plus", Loc.T("add_device"), false, delegate { host.OpenWizard(); });

            // refresh, at the bottom
            float y = ClientSize.Height - 82 * s;
            RectangleF r = new RectangleF(12 * s, y, w, 40 * s);
            bool over = IsHover("refresh");
            Draw.FillRound(g, r, 11 * s, over ? p.CardHover : p.Card);
            Draw.Outline(g, r, 11 * s, over ? p.Accent : p.Border, 1f);
            Icons.Paint(g, "refresh", new RectangleF(r.X + 14 * s, r.Y + 11 * s, 18 * s, 18 * s), host.Busy ? p.Accent : p.Fg, host.Busy ? angle : 0f);
            Draw.Text(g, host.Busy ? Loc.T("scanning") : Loc.T("refresh_now"), Draw.Bold(9.5f), p.Fg,
                      new RectangleF(r.X + 40 * s, r.Y, r.Width - 44 * s, r.Height), StringAlignment.Near);
            Clickable(r, "refresh", delegate { host.RefreshNow(); });

            string when = host.Model.Scanned ? Loc.T("updated", Loc.Ago(host.Model.LastScan)) : Loc.T("scanning");
            Draw.Text(g, when, Draw.Font(8f), p.Sub, new RectangleF(12 * s, y + 48 * s, w, 20 * s), StringAlignment.Center);
            return ClientSize.Height;
        }

        private void Item(Graphics g, int top, string key, string icon, string text, bool active, MethodInvoker click)
        {
            RectangleF r = new RectangleF(12 * s, top * s, ClientSize.Width - 24 * s, 40 * s);
            if (active) Draw.FillRound(g, r, 11 * s, Draw.Alpha(p.Accent, p.Light ? 28 : 36));
            else if (IsHover(key)) Draw.FillRound(g, r, 11 * s, p.Light ? p.Track : p.Card);
            Color fore = active ? p.Accent : IsHover(key) ? p.Fg : p.Sub;
            Icons.Paint(g, icon, new RectangleF(r.X + 13 * s, r.Y + 10 * s, 20 * s, 20 * s), fore);
            Draw.Text(g, text, Draw.Bold(10f), active || IsHover(key) ? p.Fg : p.Sub, new RectangleF(r.X + 42 * s, r.Y, r.Width - 44 * s, r.Height), StringAlignment.Near);
            Clickable(r, key, click);
        }
    }
}
