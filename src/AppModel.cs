// Pil Göstergesi - what the app knows right now, without any UI: the last results of the two scans,
// smoothing, history, remembered devices and the low-battery rule.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal class AppModel
    {
        public readonly Settings Settings;
        public readonly History History;
        public readonly KnownDevices Known;

        public List<Device> Devices = new List<Device>();   // connected now (including hidden ones)
        public bool Scanned;
        public DateTime LastScan = DateTime.MinValue;

        private List<Device> hid = new List<Device>();
        private List<Device> bt = new List<Device>();
        private readonly Smoother smoother = new Smoother();
        private readonly Dictionary<string, bool> alerted = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public AppModel(Settings settings, History history, KnownDevices known)
        {
            Settings = settings;
            History = history;
            Known = known;
        }

        // Takes the result of one or both scans (null = that scan did not run).
        // Returns the devices that need a low-battery alert now.
        public List<Device> Apply(List<Device> newHid, List<Device> newBt, DateTime now)
        {
            if (newHid != null)
            {
                foreach (Device d in newHid)
                {
                    if (!d.Smooth) continue;
                    bool stale;
                    d.Level = smoother.Apply(d.Id, Tag(d.Source), d.Level, d.Charging || d.Full, d.Raw, now, out stale);
                    d.Stale = stale;
                }
                hid = newHid;
            }
            if (newBt != null) bt = newBt;

            Devices = DriverRunner.Merge(hid, bt);
            Scanned = true;
            LastScan = now;

            // a device that lost against its twin in the merge must not linger as "not connected"
            foreach (Device d in hid)
            {
                if (!Devices.Contains(d)) Known.Forget(d.Id);
            }

            List<Device> alerts = new List<Device>();
            foreach (Device d in Devices)
            {
                Known.Remember(d);
                if (!d.HasLevel || d.Stale) continue;
                History.Add(d.Id, d.Level, d.Charging || d.Full, d.ReadAt.ToUniversalTime());

                if (!Settings.Notify || Settings.IsHidden(d)) continue;
                if ((now - d.ReadAt).TotalMinutes > 30) continue;   // an old value is no reason to alert
                bool was;
                alerted.TryGetValue(d.Id, out was);
                if (LowBattery.Check(ref was, d.Level, d.Charging || d.Full, Settings.ThresholdFor(d.Id))) alerts.Add(d);
                alerted[d.Id] = was;
            }
            Known.Save();
            return alerts;
        }

        private static string Tag(string source)
        {
            string s = source.ToUpperInvariant();
            return s.Length >= 5 ? s.Substring(0, 5) : s.PadRight(5);
        }

        public List<Device> Visible()
        {
            return Devices.FindAll(delegate (Device d) { return !Settings.IsHidden(d); });
        }

        public List<Device> Hidden()
        {
            List<Device> list = Devices.FindAll(delegate (Device d) { return Settings.IsHidden(d); });
            foreach (Device d in Remembered())
            {
                if (Settings.IsHidden(d)) list.Add(d);
            }
            return list;
        }

        public List<Device> Offline()
        {
            return Remembered().FindAll(delegate (Device d) { return !Settings.IsHidden(d); });
        }

        private List<Device> Remembered()
        {
            HashSet<string> here = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Device d in Devices) here.Add(d.Id);
            List<Device> list = new List<Device>();
            foreach (Device d in Known.All)
            {
                if (here.Contains(d.Id)) continue;
                Device c = d.Clone();
                c.Present = false;
                c.Stale = true;
                c.Charging = false;
                c.Full = false;
                list.Add(c);
            }
            list.Sort(Device.Compare);
            return list;
        }

        public Device Find(string id)
        {
            foreach (Device d in Devices)
            {
                if (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)) return d;
            }
            foreach (Device d in Remembered())
            {
                if (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)) return d;
            }
            return null;
        }

        public void Forget(string id)
        {
            Known.Forget(id);
            Known.Save();
            History.Forget(id);
            Settings.Names.Remove(id);
            Settings.Thresholds.Remove(id);
            Settings.Hidden.Remove(id);
            Settings.Custom.RemoveAll(delegate (CustomDef c) { return c.Id == id; });
            Devices.RemoveAll(delegate (Device d) { return d.Id == id; });
            hid.RemoveAll(delegate (Device d) { return d.Id == id; });
            bt.RemoveAll(delegate (Device d) { return d.Id == id; });
            alerted.Remove(id);
            Settings.Save();
        }

        public void SetHidden(Device d, bool hide)
        {
            Settings.Hidden.Remove(d.Name);   // 2.x hid by name
            if (hide) Settings.Hidden.Add(d.Id);
            else Settings.Hidden.Remove(d.Id);
            Settings.Save();
        }

        // Estimated hours of use left, or null when there is no estimate.
        public double? HoursLeft(Device d)
        {
            if (!d.Present || !d.HasLevel || d.Charging || d.Full) return null;
            double? h = Estimator.HoursLeft(History.All(d.Id), d.Level);
            if (!h.HasValue || h.Value > 24 * 90) return null;
            return h;
        }

        // "About 3d 4h left", or null when there is no estimate.
        public string TimeLeft(Device d)
        {
            double? h = HoursLeft(d);
            return h.HasValue ? Loc.T("time_left", Loc.Duration(h.Value)) : null;
        }

        // One line under the name: charging, asleep, last value, not connected...
        public string Status(Device d)
        {
            if (!d.Present) return Loc.T("status_offline", Loc.Ago(d.ReadAt));
            if (!d.HasLevel) return Loc.T(d.NoteKey.Length > 0 ? d.NoteKey : "note_nolevel");
            if (d.Full) return Loc.T("status_full");
            if (d.Charging) return Loc.T("status_charging");
            if (d.Stale) return Loc.T("status_stale");
            if ((DateTime.Now - d.ReadAt).TotalMinutes > 10) return Loc.T("status_heard", Loc.Ago(d.ReadAt));
            if (d.Level >= 100 && !d.Approx) return Loc.T("status_full");
            string left = TimeLeft(d);
            if (left != null) return left;
            return d.Approx ? Loc.T("status_approx") : Loc.T("status_ok");
        }

        public static string Percent(Device d)
        {
            if (!d.HasLevel) return "—";
            return (d.Approx ? "~" : "") + d.Level + "%";
        }
    }
}
