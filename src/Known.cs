// Pil Göstergesi - remembers devices that were seen before, so a device that is switched off or
// unplugged stays on the dashboard as "not connected" with its last level and its history.
// File: %APPDATA%\PilGostergesi\cihazlar.txt   id <TAB> kind <TAB> name <TAB> last level <TAB> charging <TAB> last seen (unix)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PilGostergesi
{
    internal class KnownDevices
    {
        private readonly string path;
        private readonly Dictionary<string, Device> map = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);

        public KnownDevices(string file)
        {
            path = file;
            Load();
        }

        public ICollection<Device> All { get { return map.Values; } }

        private void Load()
        {
            try
            {
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] p = line.Split('\t');
                    if (p.Length < 6) continue;
                    Device d = new Device();
                    d.Id = p[0];
                    d.Kind = p[1];
                    d.Name = p[2];
                    int lv;
                    long t;
                    d.Level = int.TryParse(p[3], out lv) ? lv : -1;
                    d.Charging = p[4] == "1";
                    d.ReadAt = long.TryParse(p[5], out t) ? Clock.FromUnix(t) : DateTime.MinValue;
                    d.Present = false;
                    d.Stale = true;
                    if (d.Id.Length > 0) map[d.Id] = d;
                }
            }
            catch { }
        }

        public void Remember(Device d)
        {
            if (d.Id.Length == 0) return;
            Device c = d.Clone();
            if (!c.HasLevel)
            {
                Device old;
                if (map.TryGetValue(c.Id, out old)) { c.Level = old.Level; c.ReadAt = old.ReadAt; }
            }
            map[c.Id] = c;
        }

        public void Forget(string id)
        {
            map.Remove(id);
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                StringBuilder sb = new StringBuilder();
                foreach (Device d in map.Values)
                {
                    long t = d.ReadAt == DateTime.MinValue ? 0 : Clock.ToUnix(d.ReadAt.ToUniversalTime());
                    sb.Append(d.Id).Append('\t').Append(d.Kind).Append('\t').Append(d.Name.Replace('\t', ' ')).Append('\t')
                      .Append(d.Level.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(d.Charging ? "1" : "0").Append('\t')
                      .Append(t.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
