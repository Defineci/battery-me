// Battery Me - tray application: scan loop, tray icon and menu, notifications, windows.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Battery Me")]
[assembly: AssemblyProduct("Battery Me")]
[assembly: AssemblyVersion("3.2.0.0")]
[assembly: AssemblyFileVersion("3.2.0.0")]

namespace BatteryMe
{
    internal class TrayApp : ApplicationContext, IAppHost
    {
        public const string Version = "3.2";
        private const int BluetoothEverySeconds = 240;

        private readonly AppModel model;
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip menu;
        private readonly System.Windows.Forms.Timer timer;
        private readonly Control ui;
        private Flyout flyout;
        private Dashboard dashboard;
        private Wizard wizard;
        private Icon currentIcon;
        private bool busy;
        private bool again;                 // a refresh was asked for while one was running
        private DateTime lastBluetooth = DateTime.MinValue;
        private DateTime lastFlyoutHide = DateTime.MinValue;
        private string balloonDevice;
        private readonly UpdateState update = new UpdateState();
        private DateTime nextUpdateCheck = DateTime.Now.AddSeconds(20);

        public UpdateState Update { get { return update; } }
        public AppModel Model { get { return model; } }
        public bool Busy { get { return busy; } }

        public TrayApp()
        {
            Settings settings = Settings.Load(Settings.DefaultPath());
            Loc.Init(settings.Language);
            model = new AppModel(settings, new History(AppPaths.File("gecmis")), new KnownDevices(AppPaths.File("cihazlar.txt")));
            Journal.Write("APP  ", "started (v" + Version + ", language " + Loc.Language + ")");

            ui = new Control();
            IntPtr handle = ui.Handle;   // creates the window handle that BeginInvoke needs

            menu = new ContextMenuStrip();
            menu.Items.Add("-");         // Opening does not fire for an empty menu
            menu.Opening += OnMenuOpening;

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            tray.Text = Loc.T("app_name");
            tray.MouseClick += delegate (object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ToggleFlyout(); };
            tray.MouseDoubleClick += delegate (object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenDashboard("devices"); };
            tray.BalloonTipClicked += delegate { OpenDashboard(balloonDevice ?? "devices"); };
            UpdateTray();
            tray.Visible = true;

            SystemEvents.UserPreferenceChanged += delegate
            {
                Post(delegate { UpdateTray(); });
            };
            SystemEvents.PowerModeChanged += delegate (object o, PowerModeChangedEventArgs e)
            {
                if (e.Mode == PowerModes.Resume) Post(delegate { Scan(true); });
            };

            timer = new System.Windows.Forms.Timer();
            timer.Interval = settings.RefreshSeconds * 1000;
            timer.Tick += delegate
            {
                Scan(false);
                if (model.Settings.CheckUpdates && DateTime.Now >= nextUpdateCheck) CheckUpdates(false);
            };
            timer.Start();

            Updater.CleanUp(Application.ExecutablePath);   // what an update left behind
            OldName.CleanUp(Application.ExecutablePath);
            OldName.TakeOverStartup(Application.ExecutablePath);
            Startup.Repair(Application.ExecutablePath);
            Scan(true);
        }

        private void Post(MethodInvoker action)
        {
            try { ui.BeginInvoke(action); }
            catch (InvalidOperationException) { }   // shutting down
        }

        // ---- scanning
        public void RefreshNow()
        {
            Scan(true);
        }

        private void Scan(bool everything)
        {
            if (busy)
            {
                if (everything) again = true;
                return;
            }
            busy = true;
            UpdateWindows();
            bool bluetooth = everything || (DateTime.Now - lastBluetooth).TotalSeconds >= BluetoothEverySeconds;
            if (bluetooth) lastBluetooth = DateTime.Now;
            Settings settings = model.Settings;

            ThreadPool.QueueUserWorkItem(delegate
            {
                // 1) USB / dongle devices (fast)
                List<Device> hid = null;
                try { hid = DriverRunner.ReadHid(settings); }
                catch (Exception ex) { Journal.Write("APP  ", "scan failed: " + ex.Message); }
                Post(delegate { Apply(hid, null); });

                // 2) Bluetooth (PowerShell, takes seconds)
                List<Device> bt = null;
                if (bluetooth) bt = DriverRunner.ReadBluetooth(settings);
                Post(delegate
                {
                    if (bt != null) Apply(null, bt);
                    busy = false;
                    if (again)
                    {
                        again = false;
                        Scan(true);
                    }
                    else UpdateWindows();
                });
            });
        }

        private void Apply(List<Device> hid, List<Device> bt)
        {
            List<Device> alerts;
            try { alerts = model.Apply(hid, bt, DateTime.Now); }
            catch (Exception ex)
            {
                Journal.Write("APP  ", "update failed: " + ex.Message);
                return;
            }
            UpdateTray();
            UpdateWindows();
            if (alerts.Count > 0) Alert(alerts);
        }

        private void Alert(List<Device> low)
        {
            List<string> lines = new List<string>();
            foreach (Device d in low) lines.Add(Loc.T("alert_line", model.Settings.DisplayName(d), AppModel.Percent(d)));
            balloonDevice = low[0].Id;
            tray.ShowBalloonTip(10000, Loc.T("alert_title"), string.Join("\n", lines.ToArray()), ToolTipIcon.Warning);
        }

        // ---- new versions
        public void CheckForUpdates()
        {
            CheckUpdates(true);
        }

        private void CheckUpdates(bool asked)
        {
            if (update.Phase == UpdatePhase.Checking || update.Phase == UpdatePhase.Downloading) return;
            update.Phase = UpdatePhase.Checking;
            nextUpdateCheck = DateTime.Now.AddHours(24);
            UpdateWindows();

            ThreadPool.QueueUserWorkItem(delegate
            {
                Release found = null;
                bool failed = false;
                try { found = Updater.Check(Version); }
                catch (Exception ex)
                {
                    failed = true;
                    Journal.Write("UPD  ", "check failed: " + ex.Message);
                }
                Post(delegate { Checked(found, failed, asked); });
            });
        }

        private void Checked(Release found, bool failed, bool asked)
        {
            if (failed)
            {
                // a release found earlier stays on offer; a silent check that fails says nothing
                update.Phase = update.Release != null ? UpdatePhase.Available : asked ? UpdatePhase.Failed : UpdatePhase.Idle;
            }
            else
            {
                update.Release = found;
                update.Phase = found == null ? UpdatePhase.UpToDate : UpdatePhase.Available;
                Journal.Write("UPD  ", found == null ? "this is the newest version" : "version " + found.Version + " is available");
            }
            UpdateWindows();

            // tell once per version
            if (failed || found == null || asked || model.Settings.UpdateSeen == found.Version) return;
            model.Settings.UpdateSeen = found.Version;
            model.Settings.Save();
            balloonDevice = "devices";
            tray.ShowBalloonTip(10000, Loc.T("app_name"), Loc.T("update_balloon", found.Version), ToolTipIcon.Info);
        }

        public void InstallUpdate()
        {
            Release release = update.Release;
            if (release == null || update.Phase == UpdatePhase.Downloading) return;
            update.Phase = UpdatePhase.Downloading;
            UpdateWindows();
            string exe = Application.ExecutablePath;

            ThreadPool.QueueUserWorkItem(delegate
            {
                string problem = null;
                try { Updater.Download(release, exe + ".new"); }
                catch (Exception ex) { problem = ex.Message; }
                Post(delegate { Installed(exe, problem); });
            });
        }

        private void Installed(string exe, string problem)
        {
            if (problem == null)
            {
                try { Updater.Swap(exe, exe + ".new"); }
                catch (Exception ex) { problem = ex.Message; }
            }
            if (problem == null)
            {
                Journal.Write("UPD  ", "installed " + update.Version + ", restarting");
                Program.ReleaseSingleInstance();   // so the new copy does not think one is still running
                try
                {
                    System.Diagnostics.Process.Start(exe);
                    Quit();
                    return;
                }
                catch (Exception ex) { problem = "could not start the new version: " + ex.Message; }
            }
            Journal.Write("UPD  ", "failed: " + problem);
            update.Phase = UpdatePhase.Failed;
            UpdateWindows();
        }

        // ---- tray
        private void UpdateTray()
        {
            List<Device> shown = model.Visible();
            List<Device> live = shown.FindAll(delegate (Device d) { return d.HasLevel; });
            Icon icon = IconPainter.Render(live, model.Settings.Mode, Theme.TaskbarLight());
            Icon old = currentIcon;
            tray.Icon = icon;
            currentIcon = icon;
            if (old != null) old.Dispose();

            string text;
            if (shown.Count == 0) text = model.Scanned ? Loc.T("none_short") : Loc.T("scanning");
            else
            {
                List<string> parts = new List<string>();
                foreach (Device d in shown) parts.Add(d.Label + " " + AppModel.Percent(d));
                text = string.Join(" · ", parts.ToArray());
            }
            tray.Text = text.Length > 63 ? text.Substring(0, 62) + "…" : text;   // Windows limit
        }

        private void UpdateWindows()
        {
            if (flyout != null && flyout.Visible) flyout.RefreshData();
            if (dashboard != null && !dashboard.IsDisposed) dashboard.RefreshData();
        }

        private void ToggleFlyout()
        {
            if (flyout != null && flyout.Visible)
            {
                HideFlyout();
                return;
            }
            // the click on the icon may just have closed the panel: do not reopen it
            if ((DateTime.Now - lastFlyoutHide).TotalMilliseconds < 300) return;

            if (flyout == null)
            {
                flyout = new Flyout(this);
                flyout.Deactivate += delegate { HideFlyout(); };
                flyout.DashboardClicked += delegate { HideFlyout(); OpenDashboard("devices"); };
                flyout.SettingsClicked += delegate { HideFlyout(); OpenDashboard("settings"); };
                flyout.DeviceClicked += delegate (string id) { HideFlyout(); OpenDashboard(id); };
            }
            flyout.RefreshData();
            flyout.ShowNearTray();
            if ((DateTime.Now - model.LastScan).TotalSeconds > 60) Scan(false);
        }

        private void HideFlyout()
        {
            if (flyout == null || !flyout.Visible) return;
            flyout.Hide();
            lastFlyoutHide = DateTime.Now;
        }

        // ---- windows
        private void OpenDashboard(string page)
        {
            if (dashboard == null || dashboard.IsDisposed) dashboard = new Dashboard(this);
            dashboard.Show(page);
            dashboard.Show();
            if (dashboard.WindowState == FormWindowState.Minimized) dashboard.WindowState = FormWindowState.Normal;
            dashboard.Activate();
            Native.SetForegroundWindow(dashboard.Handle);
        }

        public void OpenWizard()
        {
            if (wizard == null || wizard.IsDisposed)
            {
                wizard = new Wizard(this, HidEnum.Enumerate());
            }
            wizard.Show();
            wizard.Activate();
        }

        public void SettingsChanged(bool rebuildWindows)
        {
            Loc.Init(model.Settings.Language);
            timer.Interval = model.Settings.RefreshSeconds * 1000;
            UpdateTray();
            if (!rebuildWindows)
            {
                UpdateWindows();
                return;
            }
            // language or theme changed: build the windows again, after the current event has finished
            Post(delegate
            {
                if (flyout != null) { flyout.Dispose(); flyout = null; }
                if (dashboard != null && !dashboard.IsDisposed)
                {
                    string page = dashboard.Current;
                    Rectangle bounds = dashboard.Bounds;
                    dashboard.Dispose();
                    dashboard = new Dashboard(this);
                    dashboard.StartPosition = FormStartPosition.Manual;
                    dashboard.Bounds = bounds;
                    dashboard.Show(page);
                    dashboard.Show();
                }
            });
        }

        // ---- menu
        private void OnMenuOpening(object sender, CancelEventArgs e)
        {
            // the submenus follow the global renderer
            Palette colors = Theme.Get(model.Settings.Theme);
            ToolStripManager.Renderer = new MenuStyle(colors);
            menu.BackColor = colors.Card;
            menu.Items.Clear();
            e.Cancel = false;

            ToolStripMenuItem open = new ToolStripMenuItem(Loc.T("open_dashboard"));
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { OpenDashboard("devices"); };
            menu.Items.Add(open);
            if (update.Offered && update.Phase != UpdatePhase.Downloading)
                menu.Items.Add(Loc.T("update_to", update.Version), null, delegate { InstallUpdate(); });
            menu.Items.Add(Loc.T("refresh_now"), null, delegate { Scan(true); });

            ToolStripMenuItem view = new ToolStripMenuItem(Loc.T("tray_style"));
            ToolStripMenuItem vNum = new ToolStripMenuItem(Loc.T("tray_number"));
            vNum.Checked = model.Settings.Mode != "bars";
            vNum.Click += delegate { SetMode("number"); };
            ToolStripMenuItem vBar = new ToolStripMenuItem(Loc.T("tray_bars"));
            vBar.Checked = model.Settings.Mode == "bars";
            vBar.Click += delegate { SetMode("bars"); };
            view.DropDownItems.Add(vNum);
            view.DropDownItems.Add(vBar);
            menu.Items.Add(view);

            ToolStripMenuItem devices = new ToolStripMenuItem(Loc.T("devices"));
            List<Device> all = new List<Device>(model.Devices);
            if (all.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Loc.T("none_short"));
                none.Enabled = false;
                devices.DropDownItems.Add(none);
            }
            foreach (Device d in all)
            {
                Device dd = d;
                ToolStripMenuItem it = new ToolStripMenuItem(model.Settings.DisplayName(dd) + "  (" + AppModel.Percent(dd) + ")");
                it.Checked = !model.Settings.IsHidden(dd);
                it.Click += delegate
                {
                    model.SetHidden(dd, !model.Settings.IsHidden(dd));
                    SettingsChanged(false);
                };
                devices.DropDownItems.Add(it);
            }
            menu.Items.Add(devices);

            menu.Items.Add(Loc.T("add_device"), null, delegate { OpenWizard(); });

            ToolStripMenuItem startup = new ToolStripMenuItem(Loc.T("start_with_windows"));
            startup.Checked = IsStartupEnabled();
            startup.Click += delegate { SetStartup(!IsStartupEnabled()); };
            menu.Items.Add(startup);

            menu.Items.Add(Loc.T("settings"), null, delegate { OpenDashboard("settings"); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.T("quit"), null, delegate { Quit(); });
        }

        private void SetMode(string mode)
        {
            model.Settings.Mode = mode;
            model.Settings.Save();
            UpdateTray();
        }

        // ---- IAppHost odds and ends
        public void OpenLink(string url)
        {
            try { System.Diagnostics.Process.Start(url); }
            catch (Exception ex) { Journal.Write("APP  ", "could not open the link: " + ex.Message); }
        }

        public bool IsStartupEnabled()
        {
            return Startup.IsEnabled();
        }

        public void SetStartup(bool on)
        {
            Startup.Set(on, Application.ExecutablePath);
        }

        public void CopyLog()
        {
            Copy(Journal.Tail(150));
        }

        public void CopyDiagnostics()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    sb.AppendLine("Battery Me " + Version);
                    sb.AppendLine("--- HID ---");
                    foreach (HidCol c in HidEnum.Enumerate()) sb.AppendLine(c.Describe());
                    sb.Append(BluetoothDriver.Diagnose());
                    result = sb.ToString();
                }
                catch (Exception ex) { result = "Error: " + ex.Message; }
                Post(delegate { Copy(result); });
            });
        }

        private void Copy(string text)
        {
            try { Clipboard.SetText(text.Length == 0 ? "-" : text); }
            catch { return; }
            MessageBox.Show(Loc.T("copied"), Loc.T("app_name"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Quit()
        {
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }

    internal static class Program
    {
        private static Mutex instance;

        public static void ReleaseSingleInstance()
        {
            if (instance == null) return;
            instance.Dispose();
            instance = null;
        }

        [STAThread]
        private static void Main()
        {
            bool created;
            // still the old name, so that 3.1 and this version never run side by side
            instance = new Mutex(true, @"Local\PilGostergesi_SingleInstance", out created);
            if (!created)
            {
                // most likely the old version is still in the tray
                MessageBox.Show(Loc.T("already_running"), Loc.T("app_name"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            OldName.MoveData(AppPaths.Dir);   // before anything is written to the new folder
            string renamed = OldName.RenameExe(Application.ExecutablePath);
            if (renamed != null)
            {
                OldName.TakeOverStartup(renamed);
                ReleaseSingleInstance();
                try { System.Diagnostics.Process.Start(renamed); }
                catch (Exception ex) { Journal.Write("APP  ", "could not restart: " + ex.Message); }
                return;
            }
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate (object o, ThreadExceptionEventArgs e)
            {
                Journal.Write("CRASH", e.Exception.ToString());
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            AppDomain.CurrentDomain.UnhandledException += delegate (object o, UnhandledExceptionEventArgs e)
            {
                Journal.Write("CRASH", Convert.ToString(e.ExceptionObject));
            };
            Application.Run(new TrayApp());
            ReleaseSingleInstance();
        }
    }
}
