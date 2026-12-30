// Razer wireless mice and keyboards. Every Razer device speaks the same 90-byte feature report,
// documented by OpenRazer (driver/razerchromacommon.c, driver/razercommon.h):
//
//   0 status, 1 transaction id, 2-3 remaining packets, 4 protocol, 5 data size,
//   6 command class, 7 command id, 8-87 arguments, 88 xor of bytes 2-87, 89 reserved
//
// On Windows the report goes through HidD_SetFeature / HidD_GetFeature with a leading report id 0, so
// the buffers here are 91 bytes. The transaction id differs per model (0x1F, 0x3F or 0xFF), so the
// driver tries those three and remembers which one answered.
// Battery: class 0x07, command 0x80 (level 0-255 in argument 1, 0 = device off), 0x84 (charging).
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace PilGostergesi
{
    internal static class RazerProto
    {
        public const int ReportLength = 91;
        public const byte ClassMisc = 0x07;
        public const byte CmdBattery = 0x80;
        public const byte CmdCharging = 0x84;
        public static readonly byte[] TransactionIds = new byte[] { 0x1F, 0x3F, 0xFF };

        public static byte[] Build(byte tid, byte cls, byte cmd, byte dataSize)
        {
            byte[] r = new byte[ReportLength];
            r[0] = 0;           // report id
            r[2] = tid;
            r[6] = dataSize;
            r[7] = cls;
            r[8] = cmd;
            byte crc = 0;
            for (int i = 3; i < 89; i++) crc ^= r[i];
            r[89] = crc;
            return r;
        }

        public static int Percent(byte raw)
        {
            return (int)Math.Round(raw * 100.0 / 255.0);
        }

        // 0: answered (args filled), 1: the device answered with a refusal (status says which), 2: silence or no feature reports here
        public static int Ask(IFeatureLink link, byte tid, byte cls, byte cmd, byte dataSize, int maxSends, int waitMs, out byte[] args, out int status)
        {
            args = null;
            status = -1;
            int timeouts = 0;
            bool refused = false;
            for (int send = 0; send < maxSends; send++)
            {
                if (!link.SetFeature(Build(tid, cls, cmd, dataSize))) return 2;
                int fresh = 0;
                for (int i = 0; i < 10; i++)
                {
                    if (waitMs > 0) Thread.Sleep(waitMs);
                    byte[] buf = new byte[ReportLength];
                    if (!link.GetFeature(buf)) return 2;
                    int st = buf[1];
                    if (st == 1) continue;                         // busy
                    if (st == 0) { if (++fresh >= 3) break; continue; }   // new: not handled yet
                    if (buf[7] != cls || buf[8] != cmd) break;     // another program's answer: ask again
                    status = st;
                    if (st == 2)
                    {
                        args = new byte[80];
                        Array.Copy(buf, 9, args, 0, 80);
                        return 0;
                    }
                    if (st == 4) { if (++timeouts >= 2) return 1; break; }   // the receiver got no answer from the mouse
                    if (st == 3) { refused = true; break; }
                    return 1;                                      // 5 not supported and the rest are final
                }
            }
            return refused ? 1 : 2;
        }
    }

    internal class RazerDriver : IDriver
    {
        private const ushort Razer = 0x1532;
        private static readonly Dictionary<ushort, string> working = new Dictionary<ushort, string>();      // pid -> path
        private static readonly Dictionary<string, byte> tidFor = new Dictionary<string, byte>();            // path -> transaction id
        private static readonly Dictionary<ushort, DateTime> unsupported = new Dictionary<ushort, DateTime>();

        public string Id { get { return "razer"; } }

        private static string Clean(string product)
        {
            string n = product.Trim();
            if (n.Length == 0) return "Razer device";
            foreach (string tail in new string[] { " Dongle", " Receiver", " Wireless Receiver", " Wired" })
            {
                if (n.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - tail.Length);
            }
            return n;
        }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            Dictionary<ushort, List<HidCol>> byPid = new Dictionary<ushort, List<HidCol>>();
            foreach (HidCol c in ctx.Cols)
            {
                if (c.Vid != Razer || c.FeatLen != RazerProto.ReportLength) continue;
                List<HidCol> l;
                if (!byPid.TryGetValue(c.Pid, out l)) { l = new List<HidCol>(); byPid[c.Pid] = l; }
                l.Add(c);
            }

            foreach (KeyValuePair<ushort, List<HidCol>> kv in byPid)
            {
                DateTime until;
                if (unsupported.TryGetValue(kv.Key, out until) && DateTime.UtcNow < until) continue;

                // the mouse collection first, then by path
                List<HidCol> cols = kv.Value;
                cols.Sort(delegate (HidCol a, HidCol b)
                {
                    int ma = (a.UsagePage == 1 && a.Usage == 2) ? 0 : 1;
                    int mb = (b.UsagePage == 1 && b.Usage == 2) ? 0 : 1;
                    if (ma != mb) return ma.CompareTo(mb);
                    return string.CompareOrdinal(a.Path, b.Path);
                });
                string knownPath;
                if (working.TryGetValue(kv.Key, out knownPath))
                {
                    HidCol k = cols.Find(delegate (HidCol x) { return x.Path == knownPath; });
                    if (k != null) { cols.Remove(k); cols.Insert(0, k); }
                }

                Device d = ReadOne(kv.Key, cols);
                if (d != null) list.Add(d);
            }
            return list;
        }

        private static Device ReadOne(ushort pid, List<HidCol> cols)
        {
            bool known = working.ContainsKey(pid);
            bool answered = false;     // somebody answered, even if with a refusal
            bool everSilent = false;
            string last = "";
            foreach (HidCol c in cols)
            {
                using (HidChannel ch = HidChannel.Open(c, false, true))
                {
                    if (ch == null) continue;
                    byte[] tids = RazerProto.TransactionIds;
                    byte remembered;
                    if (tidFor.TryGetValue(c.Path, out remembered)) tids = new byte[] { remembered };
                    foreach (byte tid in tids)
                    {
                        byte[] args;
                        int status;
                        int rc = RazerProto.Ask(ch, tid, RazerProto.ClassMisc, RazerProto.CmdBattery, 0x02, known ? 4 : 2, 40, out args, out status);
                        last = "tid " + tid.ToString("X2") + " rc " + rc + " status " + status;
                        if (rc == 2) { everSilent = true; continue; }
                        answered = true;
                        if (rc != 0) continue;

                        working[pid] = c.Path;
                        tidFor[c.Path] = tid;
                        Device d = new Device();
                        d.Id = "razer:" + pid.ToString("x4");
                        d.Name = Clean(c.Product);
                        d.Kind = Kinds.Classify(c.Product);
                        if (d.Kind == Kinds.Other) d.Kind = Kinds.Mouse;
                        d.Smooth = true;
                        d.NoteKey = "note_asleep";
                        d.Raw = "tid " + tid.ToString("X2") + " level " + args[1];
                        if (args[1] == 0) return d;   // the mouse is off: no level
                        d.Level = RazerProto.Percent(args[1]);
                        byte[] ch2;
                        int st2;
                        if (RazerProto.Ask(ch, tid, RazerProto.ClassMisc, RazerProto.CmdCharging, 0x02, 2, 40, out ch2, out st2) == 0)
                        {
                            d.Charging = ch2[1] != 0 && d.Level < 100;
                            d.Full = ch2[1] != 0 && d.Level >= 100;
                        }
                        return d;
                    }
                }
            }
            if (answered && !everSilent && !known)
            {
                // every collection answered "not supported": a wired keyboard or lighting device without a battery
                unsupported[pid] = DateTime.UtcNow.AddMinutes(30);
            }
            Journal.Write("RAZER", pid.ToString("X4") + " no battery answer (" + last + ")");
            return null;
        }
    }
}
