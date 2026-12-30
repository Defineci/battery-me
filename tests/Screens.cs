// Pil Göstergesi - draws every window with sample data and saves it as a .png.
// The tests check the logic; this checks that nothing throws while painting and lets a person look at
// the result. The README pictures are made with it.   screens.bat  ->  build\screens\*.png
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using PilGostergesi;

// a stand-in for the running application
internal class ScreenHost : IAppHost
{
    public AppModel M;
    public UpdateState U = new UpdateState();
    public AppModel Model { get { return M; } }
    public bool Busy { get { return false; } }
    public UpdateState Update { get { return U; } }
    public void CheckForUpdates() { }
    public void InstallUpdate() { }
    public void RefreshNow() { }
    public void SettingsChanged(bool rebuildWindows) { }
    public void OpenWizard() { }
    public void CopyLog() { }
    public void CopyDiagnostics() { }
    public void OpenLink(string url) { }
    public bool IsStartupEnabled() { return true; }
    public void SetStartup(bool on) { }
}

internal static class Screens
{
    private static string outDir;

    [STAThread]
    private static int Main(string[] args)
    {
        outDir = args.Length > 0 ? args[0] : "screens";
        Directory.CreateDirectory(outDir);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        try
        {
            foreach (string lang in new string[] { "tr", "en" })
            {
                All(lang, "dark");
                Pair(lang, "light");
            }
            Full("tr");
            Empty("en");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.ToString());
            return 1;
        }
        Console.WriteLine("screens written to " + outDir);
        return 0;
    }

    // ---- sample data
    private static Device Make(string id, string name, string kind, int level)
    {
        Device d = new Device();
        d.Id = id;
        d.Name = name;
        d.Kind = kind;
        d.Level = level;
        d.ReadAt = DateTime.Now;
        d.Source = id;
        return d;
    }

    private static ScreenHost Host(string lang, string theme, out History history)
    {
        AppPaths.Dir = Path.Combine(Path.GetTempPath(), "pil-screens-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(AppPaths.Dir);
        Settings settings = Settings.Load(Settings.DefaultPath());
        settings.Language = lang;
        settings.Theme = theme;
        Loc.Init(lang);
        history = new History(AppPaths.File("gecmis"));
        ScreenHost host = new ScreenHost();
        host.M = new AppModel(settings, history, new KnownDevices(AppPaths.File("cihazlar.txt")));
        return host;
    }

    private static ScreenHost Sample(string lang, string theme)
    {
        History h;
        ScreenHost host = Host(lang, theme, out h);
        DateTime now = DateTime.UtcNow;

        // headset, 7 days: in use, charged twice, the computer off now and then
        int headset = 92;
        for (int m = 7 * 24 * 60; m >= 0; m -= 20)
        {
            bool charging = (m <= 4200 && m > 4080) || (m <= 900 && m > 800);
            if (charging) headset = Math.Min(100, headset + 9);
            else if ((m / 20) % 3 == 0) headset = Math.Max(8, headset - 1);
            if ((m > 2400 && m < 3000) || (m > 420 && m < 640)) continue;
            h.Add("x9", headset, charging, now.AddMinutes(-m));
        }
        int mouse = 46;
        for (int m = 24 * 60; m >= 0; m -= 20)
        {
            if ((m / 20) % 2 == 0 && mouse > 17) mouse--;
            h.Add("delux", mouse, false, now.AddMinutes(-m));
        }
        int keyboard = 12;
        for (int m = 10 * 60; m >= 0; m -= 20)
        {
            if (m < 300) keyboard = Math.Min(64, keyboard + 4);
            h.Add("bt:k380", keyboard, m < 300, now.AddMinutes(-m));
        }

        KnownDevices known = new KnownDevices(AppPaths.File("cihazlar.txt"));
        Device old = Make("ps:0ce6:usb:0", "DualSense Wireless Controller", Kinds.Gamepad, 45);
        old.ReadAt = DateTime.Now.AddHours(-26);
        known.Remember(old);
        host.M = new AppModel(host.M.Settings, h, known);

        Device kb = Make("bt:k380", "Logitech K380", Kinds.Keyboard, 64);
        kb.Charging = true;
        Device pad = Make("xinput:0", "Xbox Controller 1", Kinds.Gamepad, 50);
        pad.Approx = true;
        Apply(host, Make("x9", "MCHOSE X9", Kinds.Headphones, headset), Make("delux", "Delux M800 Pro", Kinds.Mouse, 17), kb, pad);
        return host;
    }

    private static void Apply(ScreenHost host, params Device[] devices)
    {
        host.M.Apply(new List<Device>(devices), new List<Device>(), DateTime.Now);
    }

    // ---- capture
    private static void Pump(int ms)
    {
        DateTime end = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < end)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    // the window and everything on it, back to front
    private static void Paint(Control control, Bitmap picture, Point at)
    {
        control.DrawToBitmap(picture, new Rectangle(at, control.Size));
        for (int i = control.Controls.Count - 1; i >= 0; i--)
        {
            Control child = control.Controls[i];
            if (child.Visible) Paint(child, picture, new Point(at.X + child.Left, at.Y + child.Top));
        }
    }

    private static void Save(Form form, string name)
    {
        using (Bitmap picture = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        {
            Paint(form, picture, Point.Empty);   // the first paint starts the grow-in animation
            Pump(900);
            Paint(form, picture, Point.Empty);
            picture.Save(Path.Combine(outDir, name + ".png"), ImageFormat.Png);
        }
    }

    private static Dashboard Window(ScreenHost host)
    {
        Dashboard window = new Dashboard(host);
        window.FormBorderStyle = FormBorderStyle.None;
        window.StartPosition = FormStartPosition.Manual;
        window.Location = Point.Empty;
        window.ClientSize = new Size(980, 680);
        window.Show();
        return window;
    }

    private static void Panel(ScreenHost host, string name)
    {
        using (Flyout flyout = new Flyout(host))
        {
            flyout.RefreshData();
            flyout.Show();
            Save(flyout, name);
        }
    }

    private static void Offer(ScreenHost host)
    {
        host.U.Release = new Release();
        host.U.Release.Version = "9.9.0";
        host.U.Phase = UpdatePhase.Available;
    }

    private static void All(string lang, string theme)
    {
        string tag = lang + "-" + theme + "-";
        ScreenHost host = Sample(lang, theme);
        using (Dashboard window = Window(host))
        {
            Save(window, tag + "dashboard");
            window.Show("x9");
            ((DevicePage)window.CurrentPage).SetRange(TimeSpan.FromDays(7));
            Save(window, tag + "history");
            window.CurrentPage.ScrollToEnd();
            Save(window, tag + "options");
            window.Show("delux");
            Save(window, tag + "low");
            window.Show("settings");
            Save(window, tag + "settings");
            window.CurrentPage.ScrollToEnd();
            Save(window, tag + "settings-end");
            Offer(host);
            window.Show("devices");
            Save(window, tag + "update");
            window.Show("settings");
            Save(window, tag + "settings-update");
        }
        Panel(host, tag + "panel-update");
        host.U = new UpdateState();
        Panel(host, tag + "panel");

        List<HidCol> cols = new List<HidCol>();
        string[] products = new string[] { "2.4G Wireless Receiver", "Wireless Gaming Headset" };
        for (int i = 0; i < products.Length; i++)
        {
            HidCol c = new HidCol();
            c.Vid = (ushort)(0x1234 + i);
            c.Pid = 1;
            c.Product = products[i];
            c.UsagePage = 0xFF00;
            c.Usage = 1;
            c.InLen = 32;
            c.Path = "x";
            cols.Add(c);
        }
        using (Wizard wizard = new Wizard(host, cols))
        {
            wizard.FormBorderStyle = FormBorderStyle.None;
            wizard.StartPosition = FormStartPosition.Manual;
            wizard.Location = Point.Empty;
            wizard.Show();
            Save(wizard, tag + "wizard");
        }
    }

    private static void Pair(string lang, string theme)
    {
        string tag = lang + "-" + theme + "-";
        ScreenHost host = Sample(lang, theme);
        using (Dashboard window = Window(host))
        {
            Save(window, tag + "dashboard");
            window.Show("x9");
            Save(window, tag + "history");
        }
        Panel(host, tag + "panel");
    }

    // a freshly charged headset that has sat at 100 % for hours: no made-up "10 days left"
    private static void Full(string lang)
    {
        History h;
        ScreenHost host = Host(lang, "dark", out h);
        for (int m = 5 * 60; m >= 0; m -= 20)
        {
            h.Add("x9", 100, false, DateTime.UtcNow.AddMinutes(-m));
            h.Add("delux", m > 100 ? 100 : 98, false, DateTime.UtcNow.AddMinutes(-m));
        }
        Apply(host, Make("x9", "MCHOSE X9", Kinds.Headphones, 100), Make("delux", "Delux M800 Pro", Kinds.Mouse, 98));
        using (Dashboard window = Window(host))
        {
            Save(window, lang + "-full-dashboard");
        }
        Panel(host, lang + "-full-panel");
    }

    private static void Empty(string lang)
    {
        History h;
        ScreenHost host = Host(lang, "dark", out h);
        Apply(host);
        using (Dashboard window = Window(host))
        {
            Save(window, lang + "-empty-dashboard");
        }
        Panel(host, lang + "-empty-panel");
    }
}
