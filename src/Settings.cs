// Pil Göstergesi - settings in %APPDATA%\PilGostergesi\ayar.txt (plain key=value lines).
// Keys written by 2.x are still read, so an upgrade keeps hidden devices and query switches.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace PilGostergesi
{
    // A device the user taught the app with the set-up wizard: one byte of one input report.
    internal class CustomDef
    {
        public string Name = "";
        public string Kind = Kinds.Other;
        public ushort Vid, Pid, UsagePage, Usage;
        public int ReportId = -1;      // -1: any report
        public int Index = 1;          // byte offset inside the report (0 = report id)
        public int ScaleMax = 100;     // raw value that means 100 %

        public string Id
        {
            get { return "custom:" + Vid.ToString("x4") + ":" + Pid.ToString("x4") + ":" + UsagePage.ToString("x4") + ":" + Usage.ToString("x4") + ":" + ReportId + ":" + Index; }
        }

        public string Serialize()
        {
            return Name.Replace("|", " ") + "|" + Kind + "|" + Vid + "|" + Pid + "|" + UsagePage + "|" + Usage + "|" + ReportId + "|" + Index + "|" + ScaleMax;
        }

        public static CustomDef Parse(string s)
        {
            try
            {
                string[] p = s.Split('|');
                if (p.Length < 9) return null;
                CustomDef d = new CustomDef();
                d.Name = p[0];
                d.Kind = p[1];
                d.Vid = ushort.Parse(p[2], CultureInfo.InvariantCulture);
                d.Pid = ushort.Parse(p[3], CultureInfo.InvariantCulture);
                d.UsagePage = ushort.Parse(p[4], CultureInfo.InvariantCulture);
                d.Usage = ushort.Parse(p[5], CultureInfo.InvariantCulture);
                d.ReportId = int.Parse(p[6], CultureInfo.InvariantCulture);
                d.Index = int.Parse(p[7], CultureInfo.InvariantCulture);
                d.ScaleMax = int.Parse(p[8], CultureInfo.InvariantCulture);
                if (d.ScaleMax < 1) d.ScaleMax = 100;
                return d;
            }
            catch { return null; }
        }
    }

    internal class Settings
    {
        // driver ids that can be switched off in the settings page
        public static readonly string[] DriverIds = new string[] { "x9", "delux", "playstation", "logitech", "razer", "xbox", "bluetooth" };

        public string Mode = "number";        // tray icon: number | bars
        public string Language = "auto";      // auto | en | tr
        public string Theme = "auto";         // auto | light | dark
        public bool Notify = true;
        public int Threshold = 20;            // default low-battery alert level, %
        public int RefreshSeconds = 60;
        public bool PsBluetoothFull = false;  // let the app switch a Bluetooth PlayStation pad to its full report
        public bool CheckUpdates = true;      // ask GitHub once a day whether there is a newer version
        public string UpdateSeen = "";        // the newer version a notification was already shown for
        public HashSet<string> DisabledDrivers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Thresholds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<CustomDef> Custom = new List<CustomDef>();

        public string Path;

        public static string DefaultPath()
        {
            return AppPaths.File("ayar.txt");
        }

        public bool DriverEnabled(string id)
        {
            return !DisabledDrivers.Contains(id);
        }

        public void SetDriver(string id, bool on)
        {
            if (on) DisabledDrivers.Remove(id);
            else DisabledDrivers.Add(id);
        }

        public bool IsHidden(Device d)
        {
            return Hidden.Contains(d.Id) || Hidden.Contains(d.Name);
        }

        public string DisplayName(Device d)
        {
            string n;
            return Names.TryGetValue(d.Id, out n) && n.Length > 0 ? n : d.Name;
        }

        public int ThresholdFor(string id)
        {
            int t;
            return Thresholds.TryGetValue(id, out t) ? t : Threshold;
        }

        public static Settings Load(string path)
        {
            Settings s = new Settings();
            s.Path = path;
            try
            {
                if (!File.Exists(path)) return s;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim();
                    string v = line.Substring(i + 1);
                    string vt = v.Trim();
                    int n;
                    switch (k)
                    {
                        case "mode": s.Mode = vt == "bars" ? "bars" : "number"; break;
                        case "language": s.Language = vt.Length > 0 ? vt : "auto"; break;
                        case "theme": s.Theme = (vt == "light" || vt == "dark") ? vt : "auto"; break;
                        case "notify": s.Notify = vt != "0"; break;
                        case "threshold": if (int.TryParse(vt, out n) && n >= 1 && n <= 90) s.Threshold = n; break;
                        case "refresh": if (int.TryParse(vt, out n) && n >= 15 && n <= 3600) s.RefreshSeconds = n; break;
                        case "ps_bt_full": s.PsBluetoothFull = vt == "1"; break;
                        case "check_updates": s.CheckUpdates = vt != "0"; break;
                        case "update_seen": s.UpdateSeen = vt; break;
                        case "driver_off": if (vt.Length > 0) s.DisabledDrivers.Add(vt); break;
                        case "hidden":
                        case "gizli": if (v.Length > 0) s.Hidden.Add(v); break;
                        case "name":
                            {
                                int j = v.IndexOf('\t');
                                if (j > 0) s.Names[v.Substring(0, j)] = v.Substring(j + 1);
                                break;
                            }
                        case "threshold_for":
                            {
                                int j = v.IndexOf('\t');
                                if (j > 0 && int.TryParse(v.Substring(j + 1), out n) && n >= 1 && n <= 90) s.Thresholds[v.Substring(0, j)] = n;
                                break;
                            }
                        case "custom":
                            {
                                CustomDef c = CustomDef.Parse(v);
                                if (c != null) s.Custom.Add(c);
                                break;
                            }
                        // keys written by version 2.x
                        case "kulaklik_sorgu": if (vt == "0") s.DisabledDrivers.Add("x9"); break;
                        case "mouse_sorgu": if (vt == "0") s.DisabledDrivers.Add("delux"); break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                string p = Path ?? DefaultPath();
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
                List<string> lines = new List<string>();
                lines.Add("mode=" + Mode);
                lines.Add("language=" + Language);
                lines.Add("theme=" + Theme);
                lines.Add("notify=" + (Notify ? "1" : "0"));
                lines.Add("threshold=" + Threshold);
                lines.Add("refresh=" + RefreshSeconds);
                lines.Add("ps_bt_full=" + (PsBluetoothFull ? "1" : "0"));
                lines.Add("check_updates=" + (CheckUpdates ? "1" : "0"));
                if (UpdateSeen.Length > 0) lines.Add("update_seen=" + UpdateSeen);
                foreach (string d in DisabledDrivers) lines.Add("driver_off=" + d);
                foreach (string h in Hidden) lines.Add("hidden=" + h);
                foreach (KeyValuePair<string, string> kv in Names) lines.Add("name=" + kv.Key + "\t" + kv.Value.Replace("\t", " ").Replace("\r", " ").Replace("\n", " "));
                foreach (KeyValuePair<string, int> kv in Thresholds) lines.Add("threshold_for=" + kv.Key + "\t" + kv.Value);
                foreach (CustomDef c in Custom) lines.Add("custom=" + c.Serialize());
                File.WriteAllLines(p, lines.ToArray(), Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "PilGostergesi";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return k != null && k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        // "Start with Windows" was on for a copy in another folder (an older version): point it at this one.
        public static void Repair(string exePath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    string value = k.GetValue(ValueName) as string;
                    if (value != null && value.Trim('"') != exePath) k.SetValue(ValueName, "\"" + exePath + "\"");
                }
            }
            catch { }
        }

        public static void Set(bool on, string exePath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(ValueName, "\"" + exePath + "\"");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }
}
