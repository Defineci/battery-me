// Pil Göstergesi - dashboard settings page: grouped cards, every option visible at once.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PilGostergesi
{
    internal class SettingsPage : Page
    {
        private const int Pad = 28;
        private const int RowH = 50;

        private readonly IAppHost host;
        private readonly Settings settings;
        private bool startup;

        // the card being drawn
        private float left, right, line;
        private int rows;

        public SettingsPage(IAppHost host, Palette palette, float scale) : base(palette, scale)
        {
            this.host = host;
            settings = host.Model.Settings;
            startup = host.IsStartupEnabled();
        }

        private void Commit(bool rebuild)
        {
            settings.Save();
            host.SettingsChanged(rebuild);
            Invalidate();
        }

        protected override float Render(Graphics g, float width)
        {
            float w = Math.Min(width - 2 * Pad * s, 720 * s);
            left = Pad * s;
            right = left + w;
            float y = 22 * s;

            Draw.Text(g, Loc.T("settings"), Draw.Bold(19f), p.Fg, new RectangleF(left - 3 * s, y, w, 36 * s), StringAlignment.Near);
            y += 52 * s;

            y = General(g, y);
            y = Appearance(g, y);
            y = Updates(g, y);
            y = Families(g, y);
            y = Troubleshooting(g, y);
            y = About(g, y);
            return y + 10 * s;
        }

        // ---- card layout helpers: the height is known from the number of rows before drawing
        private float Begin(Graphics g, float y, string title, float bodyHeight)
        {
            Draw.Text(g, title, Draw.Bold(10.5f), p.Sub, new RectangleF(left - 1 * s, y, right - left, 24 * s), StringAlignment.Near);
            y += 30 * s;
            Draw.Panel(g, new RectangleF(left, y, right - left, bodyHeight + 8 * s), p, s, p.Card, p.Border);
            line = y + 4 * s;
            rows = 0;
            return y + bodyHeight + 8 * s + 18 * s;
        }

        // one row: label on the left; returns the vertical middle for the control on the right
        private float Row(Graphics g, string label)
        {
            if (rows++ > 0)
            {
                using (Pen pen = new Pen(p.Border))
                {
                    g.DrawLine(pen, left + 16 * s, line, right - 16 * s, line);
                }
            }
            Draw.Text(g, label, Draw.Font(10f), p.Fg, new RectangleF(left + 16 * s, line, right - left - 100 * s, RowH * s), StringAlignment.Near);
            float middle = line + RowH * s / 2;
            line += RowH * s;
            return middle;
        }

        private void Pick(Graphics g, string label, string key, string[] items, int selected, Action<int> choose)
        {
            float middle = Row(g, label);
            float cw = ChoiceWidth(g, items);
            Choice(g, right - cw - 14 * s, middle - 16 * s, key, items, selected, choose);
        }

        private void Flag(Graphics g, string label, string key, bool on, MethodInvoker flip)
        {
            float middle = Row(g, label);
            Switch(g, right - 16 * s, middle, key, on, flip);
        }

        private float General(Graphics g, float y)
        {
            float next = Begin(g, y, Loc.T("general"), 4 * RowH * s);

            Flag(g, Loc.T("start_with_windows"), "startup", startup, delegate
            {
                host.SetStartup(!startup);
                startup = host.IsStartupEnabled();
                Invalidate();
            });
            Flag(g, Loc.T("notify_low"), "notify", settings.Notify, delegate
            {
                settings.Notify = !settings.Notify;
                Commit(false);
            });

            float middle = Row(g, Loc.T("default_threshold"));
            Stepper(g, right - 14 * s, middle - 16 * s, "default", settings.Threshold + "%",
                    delegate { settings.Threshold = Math.Max(5, settings.Threshold - 5); Commit(false); },
                    delegate { settings.Threshold = Math.Min(90, settings.Threshold + 5); Commit(false); });

            int[] seconds = new int[] { 30, 60, 120, 300 };
            Pick(g, Loc.T("refresh_every"), "every",
                 new string[] { "30 " + Loc.T("unit_s"), "1 " + Loc.T("unit_m"), "2 " + Loc.T("unit_m"), "5 " + Loc.T("unit_m") },
                 Array.IndexOf(seconds, settings.RefreshSeconds),
                 delegate (int i) { settings.RefreshSeconds = seconds[i]; Commit(false); });
            return next;
        }

        private float Appearance(Graphics g, float y)
        {
            float next = Begin(g, y, Loc.T("appearance"), 3 * RowH * s);

            string[] themes = new string[] { "auto", "light", "dark" };
            Pick(g, Loc.T("theme"), "theme", new string[] { Loc.T("auto_short"), Loc.T("theme_light"), Loc.T("theme_dark") },
                 Math.Max(0, Array.IndexOf(themes, settings.Theme)),
                 delegate (int i) { settings.Theme = themes[i]; Commit(true); });

            string[] langs = new string[] { "auto", "en", "tr" };
            Pick(g, Loc.T("language"), "language", new string[] { Loc.T("auto_short"), "English", "Türkçe" },
                 Math.Max(0, Array.IndexOf(langs, settings.Language)),
                 delegate (int i) { settings.Language = langs[i]; Commit(true); });

            Pick(g, Loc.T("tray_style"), "tray", new string[] { Loc.T("tray_number"), Loc.T("tray_bars") },
                 settings.Mode == "bars" ? 1 : 0,
                 delegate (int i) { settings.Mode = i == 1 ? "bars" : "number"; Commit(false); });
            return next;
        }

        private float Updates(Graphics g, float y)
        {
            float next = Begin(g, y, Loc.T("updates"), 2 * RowH * s);
            UpdateState u = host.Update;

            string state;
            string button = Loc.T("check_now");
            Look look = Look.Normal;
            MethodInvoker act = delegate { host.CheckForUpdates(); Invalidate(); };
            switch (u.Phase)
            {
                case UpdatePhase.Checking:
                    state = Loc.T("update_checking");
                    button = null;
                    break;
                case UpdatePhase.UpToDate:
                    state = Loc.T("update_current", TrayApp.Version);
                    break;
                case UpdatePhase.Available:
                    state = Loc.T("update_available", u.Version);
                    button = Loc.T("update_install");
                    look = Look.Primary;
                    act = delegate { host.InstallUpdate(); };
                    break;
                case UpdatePhase.Downloading:
                    state = Loc.T("update_downloading");
                    button = null;
                    break;
                case UpdatePhase.Failed:
                    if (u.Offered)
                    {
                        state = Loc.T("update_failed_install");
                        button = Loc.T("open_download");
                        act = delegate { host.OpenLink(Updater.DownloadPage); };
                    }
                    else state = Loc.T("update_failed_check");
                    break;
                default:
                    state = Loc.T("version", TrayApp.Version);
                    break;
            }

            float middle = Row(g, state);
            if (button != null)
            {
                float bw = ButtonWidth(g, button, false);
                PushButton(g, new RectangleF(right - bw - 14 * s, middle - 17 * s, bw, 34 * s), "check", button, null, look, act);
            }

            Flag(g, Loc.T("update_auto"), "autoupdate", settings.CheckUpdates, delegate
            {
                settings.CheckUpdates = !settings.CheckUpdates;
                Commit(false);
            });
            return next;
        }

        private float Families(Graphics g, float y)
        {
            float textW = right - left - 32 * s;
            float note = (float)Math.Ceiling(g.MeasureString(Loc.T("device_families_note"), Draw.Font(9f), (int)textW).Height) + 20 * s;
            float ps = (float)Math.Ceiling(g.MeasureString(Loc.T("ps_bluetooth_note"), Draw.Font(9f), (int)textW).Height) + 14 * s;
            float next = Begin(g, y, Loc.T("device_families"), note + (Settings.DriverIds.Length + 1) * RowH * s + ps);

            Draw.Paragraph(g, Loc.T("device_families_note"), Draw.Font(9f), p.Sub, left + 14 * s, line + 8 * s, textW, StringAlignment.Near);
            line += note;
            rows = 1;   // a divider above the first switch

            foreach (string one in Settings.DriverIds)
            {
                string driver = one;
                Flag(g, Loc.T("drv_" + driver), "drv:" + driver, settings.DriverEnabled(driver), delegate
                {
                    settings.SetDriver(driver, !settings.DriverEnabled(driver));
                    Commit(false);
                    host.RefreshNow();
                });
            }
            Flag(g, Loc.T("ps_bluetooth"), "psbt", settings.PsBluetoothFull, delegate
            {
                settings.PsBluetoothFull = !settings.PsBluetoothFull;
                Commit(false);
                host.RefreshNow();
            });
            Draw.Paragraph(g, Loc.T("ps_bluetooth_note"), Draw.Font(9f), p.Sub, left + 14 * s, line - 6 * s, textW, StringAlignment.Near);
            return next;
        }

        private float Troubleshooting(Graphics g, float y)
        {
            float next = Begin(g, y, Loc.T("troubleshooting"), 58 * s);
            float x = left + 16 * s;
            float first = ButtonWidth(g, Loc.T("copy_log"), true);
            PushButton(g, new RectangleF(x, line + 11 * s, first, 36 * s), "log", Loc.T("copy_log"), "copy", Look.Normal, delegate { host.CopyLog(); });
            float second = ButtonWidth(g, Loc.T("copy_diagnostics"), true);
            PushButton(g, new RectangleF(x + first + 10 * s, line + 11 * s, second, 36 * s), "diag", Loc.T("copy_diagnostics"), "copy", Look.Normal,
                       delegate { host.CopyDiagnostics(); });
            return next;
        }

        private float About(Graphics g, float y)
        {
            float textW = right - left - 32 * s;
            float note = (float)Math.Ceiling(g.MeasureString(Loc.T("about_text"), Draw.Font(9f), (int)textW).Height) + 6 * s;
            float next = Begin(g, y, Loc.T("about"), 70 * s + note + 52 * s);

            Icons.Logo(g, new RectangleF(left + 16 * s, line + 14 * s, 42 * s, 42 * s));
            Draw.Text(g, Loc.T("app_name"), Draw.Bold(11.5f), p.Fg, new RectangleF(left + 68 * s, line + 14 * s, textW - 52 * s, 22 * s), StringAlignment.Near);
            Draw.Text(g, Loc.T("version", TrayApp.Version), Draw.Font(9f), p.Sub, new RectangleF(left + 68 * s, line + 36 * s, textW - 52 * s, 20 * s), StringAlignment.Near);
            Draw.Paragraph(g, Loc.T("about_text"), Draw.Font(9f), p.Sub, left + 14 * s, line + 68 * s, textW, StringAlignment.Near);

            float bw = ButtonWidth(g, Loc.T("open_github"), true);
            PushButton(g, new RectangleF(left + 16 * s, line + 72 * s + note, bw, 36 * s), "github", Loc.T("open_github"), "link", Look.Normal,
                       delegate { host.OpenLink(Updater.ProjectUrl); });
            return next;
        }
    }
}
