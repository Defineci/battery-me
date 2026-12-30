// Pil Göstergesi - the main window: navigation on the left, one page on the right.
using System;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    // What the windows need from the application.
    internal interface IAppHost
    {
        AppModel Model { get; }
        bool Busy { get; }          // a battery read is running
        UpdateState Update { get; }
        void CheckForUpdates();
        void InstallUpdate();
        void RefreshNow();
        void SettingsChanged(bool rebuildWindows);
        void OpenWizard();
        void CopyLog();
        void CopyDiagnostics();
        void OpenLink(string url);
        bool IsStartupEnabled();
        void SetStartup(bool on);
    }

    internal class Dashboard : Form
    {
        private readonly IAppHost host;
        private Palette p;
        private readonly float s;
        private readonly Sidebar side;
        private readonly Panel content;
        private readonly Timer clock = new Timer();     // keeps the "updated x ago" texts moving
        private Page page;
        private string current = "devices";             // devices | settings | a device id

        public Dashboard(IAppHost host)
        {
            this.host = host;
            using (Graphics g = CreateGraphics())
            {
                s = g.DpiX / 96f;
            }
            AutoScaleMode = AutoScaleMode.None;
            Text = Loc.T("app_name");
            Font = Draw.Font(9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min((int)(980 * s), screen.Width - (int)(40 * s)), Math.Min((int)(680 * s), screen.Height - (int)(60 * s)));
            MinimumSize = new Size((int)(760 * s), (int)(520 * s));
            Icon icon = Draw.AppIcon();
            if (icon != null) Icon = icon;
            KeyPreview = true;
            p = Theme.Get(host.Model.Settings.Theme);
            BackColor = p.Bg;

            side = new Sidebar(host, p, s);
            side.Dock = DockStyle.Left;
            side.Width = (int)(Sidebar.Wide * s);
            side.Chosen += delegate (string what) { Show(what); };

            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = p.Bg;

            Controls.Add(content);
            Controls.Add(side);

            clock.Interval = 10000;
            clock.Tick += delegate { side.Invalidate(); };
            clock.Start();

            Show(current);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) clock.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (p != null) Draw.TitleBar(this, p, p.Side);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5) host.RefreshNow();
            if (e.KeyCode == Keys.Escape)
            {
                if (current != "devices") Show("devices");
                else Close();
            }
        }

        public string Current { get { return current; } }

        public Page CurrentPage { get { return page; } }

        public void Show(string what)
        {
            if (what != "devices" && what != "settings" && host.Model.Find(what) == null) what = "devices";
            DevicePage open = page as DevicePage;
            if (open != null) open.CommitName();

            // the same page again (the tray double click): keep it, with its scroll position
            if (page != null && what == current)
            {
                RefreshData();
                return;
            }
            current = what;

            Page old = page;
            if (what == "settings") page = new SettingsPage(host, p, s);
            else if (what == "devices")
            {
                DevicesPage list = new DevicesPage(host, p, s);
                list.DeviceClicked += delegate (string id) { Show(id); };
                page = list;
            }
            else
            {
                DevicePage device = new DevicePage(host, p, s, what);
                device.Back += delegate { Show("devices"); };
                page = device;
            }
            page.Dock = DockStyle.Fill;
            content.Controls.Add(page);
            if (old != null)
            {
                content.Controls.Remove(old);
                old.Dispose();
            }
            side.Current = what;
            RefreshData();
        }

        public void RefreshData()
        {
            if (page != null) page.Invalidate();
            side.RefreshData();
        }
    }
}
