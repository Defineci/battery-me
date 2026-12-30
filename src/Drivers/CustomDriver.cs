// Devices taught with the set-up wizard: one byte of one input report is the battery. Many wireless
// devices only send it when they power on, so the app keeps a listener open on the collection and
// remembers the last value it heard.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal class CustomListener : IDisposable
    {
        public readonly CustomDef Def;
        private HidChannel channel;
        private readonly object gate = new object();
        private int level = -1;
        private DateTime at = DateTime.MinValue;

        public CustomListener(CustomDef def)
        {
            Def = def;
        }

        public bool Alive { get { return channel != null && channel.IsAlive; } }

        public void Start(HidCol col)
        {
            Stop();
            channel = HidChannel.Open(col, true, false, new Action<byte[]>(OnFrame));
        }

        public void Stop()
        {
            if (channel != null)
            {
                channel.Dispose();
                channel = null;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        public void OnFrame(byte[] f)
        {
            int v = Decode(Def, f);
            if (v < 0) return;
            lock (gate)
            {
                level = v;
                at = DateTime.Now;
            }
        }

        public bool Last(out int lv, out DateTime when)
        {
            lock (gate)
            {
                lv = level;
                when = at;
                return level >= 0;
            }
        }

        // The level a frame carries for this definition, or -1.
        public static int Decode(CustomDef def, byte[] f)
        {
            if (f == null || f.Length <= def.Index) return -1;
            if (def.ReportId >= 0 && f[0] != def.ReportId) return -1;
            int raw = f[def.Index];
            if (raw < 1 || raw > def.ScaleMax) return -1;
            return (int)Math.Round(raw * 100.0 / def.ScaleMax);
        }
    }

    internal class CustomDriver : IDriver
    {
        private static readonly Dictionary<string, CustomListener> listeners = new Dictionary<string, CustomListener>();

        public string Id { get { return "custom"; } }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            HashSet<string> wanted = new HashSet<string>();
            foreach (CustomDef def in ctx.Settings.Custom)
            {
                wanted.Add(def.Id);
                HidCol col = ctx.Cols.Find(delegate (HidCol c)
                {
                    return c.Vid == def.Vid && c.Pid == def.Pid && c.UsagePage == def.UsagePage && c.Usage == def.Usage && c.InLen > 0;
                });

                CustomListener l;
                listeners.TryGetValue(def.Id, out l);
                if (col == null)
                {
                    if (l != null && !l.Alive) l.Stop();
                    continue;   // not plugged in: the device stays on the dashboard as "not connected"
                }
                if (l == null)
                {
                    l = new CustomListener(def);
                    listeners[def.Id] = l;
                }
                if (!l.Alive) l.Start(col);

                Device d = new Device();
                d.Id = def.Id;
                d.Name = def.Name;
                d.Kind = def.Kind;
                d.Approx = def.ScaleMax < 100;
                d.NoteKey = "note_waiting";
                int lv;
                DateTime when;
                if (l.Last(out lv, out when))
                {
                    d.Level = lv;
                    d.ReadAt = when;
                    d.Raw = "custom byte " + def.Index;
                }
                list.Add(d);
            }

            List<string> drop = new List<string>();
            foreach (string id in listeners.Keys)
            {
                if (!wanted.Contains(id)) drop.Add(id);
            }
            foreach (string id in drop)
            {
                listeners[id].Dispose();
                listeners.Remove(id);
            }
            return list;
        }
    }
}
