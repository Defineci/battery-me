// Pil Göstergesi - battery history. One small CSV per device in %APPDATA%\PilGostergesi\gecmis\:
//   <unix seconds>,<level>,<charging 0/1>
// A line is written when the level or the charging flag changes, or as a heartbeat every 20
// minutes while nothing changes, so flat stretches still count as time spent.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PilGostergesi
{
    internal class History
    {
        public const int KeepDays = 8;
        public const int HeartbeatSeconds = 20 * 60;
        // two samples further apart than this: the device was not being watched in between
        public const long GapSeconds = 45 * 60;

        private readonly string dir;
        private readonly object gate = new object();
        private readonly Dictionary<string, List<Sample>> cache = new Dictionary<string, List<Sample>>(StringComparer.OrdinalIgnoreCase);

        public History(string directory)
        {
            dir = directory;
        }

        private string FileFor(string id)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in id)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.') sb.Append(c);
                else sb.Append('_');
            }
            return Path.Combine(dir, sb.ToString() + ".csv");
        }

        private List<Sample> Load(string id)
        {
            List<Sample> list;
            if (cache.TryGetValue(id, out list)) return list;
            list = new List<Sample>();
            string path = FileFor(id);
            bool pruned = false;
            try
            {
                if (File.Exists(path))
                {
                    long limit = Clock.NowUnix() - KeepDays * 86400L;
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string[] p = line.Split(',');
                        long t;
                        int lv;
                        if (p.Length < 3) continue;
                        if (!long.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) continue;
                        if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out lv)) continue;
                        if (lv < 0 || lv > 100) continue;
                        if (t < limit) { pruned = true; continue; }
                        list.Add(new Sample(t, lv, p[2].Trim() == "1"));
                    }
                }
            }
            catch { }
            cache[id] = list;
            if (pruned) Rewrite(id, list);
            return list;
        }

        private void Rewrite(string id, List<Sample> list)
        {
            try
            {
                Directory.CreateDirectory(dir);
                StringBuilder sb = new StringBuilder();
                foreach (Sample s in list) sb.Append(Line(s));
                File.WriteAllText(FileFor(id), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string Line(Sample s)
        {
            return s.T.ToString(CultureInfo.InvariantCulture) + "," + s.Level.ToString(CultureInfo.InvariantCulture) + "," + (s.Charging ? "1" : "0") + "\n";
        }

        // Records a reading if it changes anything (or the heartbeat is due). Returns true if it wrote a line.
        public bool Add(string id, int level, bool charging, DateTime utcNow)
        {
            if (level < 0 || level > 100) return false;
            lock (gate)
            {
                List<Sample> list = Load(id);
                long t = Clock.ToUnix(utcNow);
                if (list.Count > 0)
                {
                    Sample last = list[list.Count - 1];
                    if (last.Level == level && last.Charging == charging && t - last.T < HeartbeatSeconds) return false;
                    if (t < last.T) return false;   // clock moved back: ignore
                }
                Sample s = new Sample(t, level, charging);
                list.Add(s);
                try
                {
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(FileFor(id), Line(s), Encoding.UTF8);
                }
                catch { }
                return true;
            }
        }

        // Samples of the last `range`, oldest first. Includes the reading just before the window so a chart starts at the edge.
        public List<Sample> Get(string id, TimeSpan range)
        {
            lock (gate)
            {
                List<Sample> list = Load(id);
                long from = Clock.NowUnix() - (long)range.TotalSeconds;
                List<Sample> result = new List<Sample>();
                Sample? before = null;
                foreach (Sample s in list)
                {
                    if (s.T < from) before = s;
                    else result.Add(s);
                }
                // carry it only if it was still current at the edge (not from before a long pause)
                if (before.HasValue && from - before.Value.T <= 2 * HeartbeatSeconds) result.Insert(0, new Sample(from, before.Value.Level, before.Value.Charging));
                return result;
            }
        }

        public List<Sample> All(string id)
        {
            lock (gate)
            {
                return new List<Sample>(Load(id));
            }
        }

        public void Forget(string id)
        {
            lock (gate)
            {
                cache.Remove(id);
                try { File.Delete(FileFor(id)); } catch { }
            }
        }

        // test helper: put samples straight into the cache
        public void Seed(string id, List<Sample> samples)
        {
            lock (gate)
            {
                cache[id] = new List<Sample>(samples);
            }
        }
    }
}
