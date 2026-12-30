// Logitech mice and keyboards that speak HID++ 2.0, through a receiver (Bolt, Unifying, Lightspeed) or directly
// (cable, Bluetooth). Feature numbers and meanings follow Linux's hid-logitech-hidpp.c and Solaar.
//
// Long report: 0x11 <device> <feature index> <function << 4 | software id> <params...>   (20 bytes)
// The protocol code only talks to IHidLink, so the tests drive it with a fake device.
using System;
using System.Collections.Generic;
using System.Text;

namespace PilGostergesi
{
    internal static class Hidpp
    {
        public const byte LongReport = 0x11;
        public const int LongLength = 20;
        public const byte SoftwareId = 0x0B;
        public const byte Direct = 0xFF;

        public const ushort FeatDeviceName = 0x0005;
        public const ushort FeatBatteryStatus = 0x1000;
        public const ushort FeatBatteryVoltage = 0x1001;
        public const ushort FeatUnifiedBattery = 0x1004;

        // percent of a single lithium cell by voltage (mV)
        private static readonly int[][] CellCurve = new int[][]
        {
            new int[] { 4190, 100 }, new int[] { 4060, 90 }, new int[] { 3980, 80 }, new int[] { 3920, 70 },
            new int[] { 3870, 60 }, new int[] { 3830, 50 }, new int[] { 3790, 40 }, new int[] { 3760, 30 },
            new int[] { 3730, 20 }, new int[] { 3690, 10 }, new int[] { 3500, 0 }
        };

        public static byte[] Request(byte device, byte index, int fn, params byte[] p)
        {
            byte[] r = new byte[LongLength];
            r[0] = LongReport;
            r[1] = device;
            r[2] = index;
            r[3] = (byte)((fn << 4) | SoftwareId);
            for (int i = 0; i < p.Length && 4 + i < r.Length; i++) r[4 + i] = p[i];
            return r;
        }

        // Is this frame the answer to exactly this call? ps gets the parameter bytes; error is -1 or the error code.
        public static bool IsReply(byte[] f, byte device, byte index, int fn, out byte[] ps, out int error)
        {
            ps = null;
            error = -1;
            if (f == null || f.Length < 6 || f[0] != LongReport || f[1] != device) return false;
            byte fnSw = (byte)((fn << 4) | SoftwareId);
            if (f[2] == 0xFF || f[2] == 0x8F)
            {
                // an error belongs to this call only if it repeats the call's feature index and function:
                // other software (G HUB, Options+) talks to the same device and its errors arrive here too
                if (f[3] != index || f[4] != fnSw) return false;
                error = f[5];
                return true;
            }
            if (f[2] != index || f[3] != fnSw) return false;
            ps = new byte[f.Length - 4];
            Array.Copy(f, 4, ps, 0, ps.Length);
            return true;
        }

        // 0: answered, 1: the device refused or is not reachable, 2: silence
        public static int Call(IHidLink link, byte device, byte index, int fn, byte[] p, int timeoutMs, out byte[] ps, out int error)
        {
            ps = null;
            error = -1;
            link.Drain();
            if (!link.Send(Request(device, index, fn, p))) return 2;
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) return 2;
                byte[] f = link.Receive(left);
                if (f == null) return 2;
                if (IsReply(f, device, index, fn, out ps, out error)) return error >= 0 ? 1 : 0;
            }
        }

        // Index of a feature in the device's feature table, 0 if it has none.
        public static int FeatureIndex(IHidLink link, byte device, ushort feature, int timeoutMs, out int status)
        {
            byte[] ps;
            int error;
            status = Call(link, device, 0x00, 0, new byte[] { (byte)(feature >> 8), (byte)(feature & 0xFF) }, timeoutMs, out ps, out error);
            if (status != 0) return 0;
            return ps[0];
        }

        // 0x1004: <percent> <level flags> <charging status> <external power>. Some devices only send levels.
        public static void ParseUnified(byte[] p, out int level, out bool charging)
        {
            int cap = p[0];
            if (cap == 0)
            {
                // full, good, low, critical
                if ((p[1] & 8) != 0) cap = 100;
                else if ((p[1] & 4) != 0) cap = 50;
                else if ((p[1] & 2) != 0) cap = 20;
                else if ((p[1] & 1) != 0) cap = 5;
            }
            bool full = p[2] == 3;
            level = full ? 100 : cap;
            charging = p[2] == 1 || p[2] == 2;
        }

        // 0x1000: <percent> <next level> <status>. Some devices send 0 % while charging.
        public static void ParseStatus(byte[] p, out int level, out bool charging)
        {
            bool full = p[2] == 3;
            level = full ? 100 : p[0];
            charging = p[2] == 1 || p[2] == 2 || p[2] == 4;
        }

        // 0x1001: <millivolts, big endian> <flags>
        public static void ParseVoltage(byte[] p, out int level, out bool charging)
        {
            int mv = (p[0] << 8) | p[1];
            charging = (p[2] & 0x80) != 0 && (p[2] & 0x07) < 2;
            level = charging && (p[2] & 0x07) == 1 ? 100 : FromVoltage(mv);
        }

        public static int FromVoltage(int mv)
        {
            if (mv >= CellCurve[0][0]) return 100;
            for (int i = 1; i < CellCurve.Length; i++)
            {
                int hiV = CellCurve[i - 1][0], hiP = CellCurve[i - 1][1];
                int loV = CellCurve[i][0], loP = CellCurve[i][1];
                if (mv >= loV) return loP + (hiP - loP) * (mv - loV) / (hiV - loV);
            }
            return 0;
        }

        // Reads the battery of one device. Returns 0 on success, 1 refused / not reachable, 2 silence.
        public static int ReadBattery(IHidLink link, byte device, int timeoutMs, out int level, out bool charging, out string how)
        {
            level = -1;
            charging = false;
            how = "";
            int worst = 2;
            ushort[] feats = new ushort[] { FeatUnifiedBattery, FeatBatteryStatus, FeatBatteryVoltage };
            foreach (ushort feat in feats)
            {
                int status;
                int idx = FeatureIndex(link, device, feat, timeoutMs, out status);
                if (status == 1) worst = 1;
                if (status == 2) return worst == 1 ? 1 : 2;   // silence on the first question: nobody is there
                if (idx == 0) continue;

                byte[] ps;
                int error;
                int fn = feat == FeatUnifiedBattery ? 1 : 0;
                int rc = Call(link, device, (byte)idx, fn, new byte[0], timeoutMs, out ps, out error);
                if (rc != 0) { worst = Math.Min(worst, rc); continue; }
                if (feat == FeatUnifiedBattery) ParseUnified(ps, out level, out charging);
                else if (feat == FeatBatteryStatus) ParseStatus(ps, out level, out charging);
                else ParseVoltage(ps, out level, out charging);
                how = "feature 0x" + feat.ToString("X4") + " " + BitConverter.ToString(ps, 0, Math.Min(ps.Length, 4));
                if (level >= 1 && level <= 100) return 0;
                level = -1;
            }
            return worst;
        }

        // Device name through feature 0x0005 (count, then 16 characters per call). Null if there is none.
        public static string ReadName(IHidLink link, byte device, int timeoutMs, out string type)
        {
            type = "";
            int status;
            int idx = FeatureIndex(link, device, FeatDeviceName, timeoutMs, out status);
            if (idx == 0) return null;
            byte[] ps;
            int error;
            if (Call(link, device, (byte)idx, 0, new byte[0], timeoutMs, out ps, out error) != 0) return null;
            int count = ps[0];
            if (count < 1 || count > 60) return null;

            StringBuilder sb = new StringBuilder();
            while (sb.Length < count)
            {
                if (Call(link, device, (byte)idx, 1, new byte[] { (byte)sb.Length }, timeoutMs, out ps, out error) != 0) break;
                int before = sb.Length;
                for (int i = 0; i < ps.Length && sb.Length < count; i++)
                {
                    if (ps[i] == 0) break;
                    sb.Append((char)ps[i]);
                }
                if (sb.Length == before) break;
            }

            if (Call(link, device, (byte)idx, 2, new byte[0], timeoutMs, out ps, out error) == 0)
            {
                switch (ps[0])
                {
                    case 0:
                    case 2: type = Kinds.Keyboard; break;
                    case 3:
                    case 4:
                    case 5: type = Kinds.Mouse; break;
                }
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }
    }

    internal class LogitechDriver : IDriver
    {
        private const ushort Logitech = 0x046D;
        private const int ReplyMs = 400;
        private static readonly TimeSpan EmptySlotRetry = TimeSpan.FromMinutes(10);

        private class Seen
        {
            public string Name = "";
            public string Kind = Kinds.Other;
            public DateTime EmptyAt = DateTime.MinValue;    // last time nobody answered in this slot
            public bool Found;
        }

        // key: receiver product id + slot
        private static readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>();

        public string Id { get { return "logitech"; } }

        private static bool IsLongCollection(HidCol c)
        {
            return c.Vid == Logitech && (c.Is(Logitech, 0xFF00, 0x0002) || c.Is(Logitech, 0xFF43, 0x0202) || c.Is(Logitech, 0xFF43, 0x0302));
        }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            foreach (HidCol c in ctx.Cols)
            {
                if (!IsLongCollection(c)) continue;
                using (HidChannel ch = HidChannel.Open(c, true, true))
                {
                    if (ch == null) continue;
                    // a device on a cable or Bluetooth answers on index 0xFF; a receiver has slots 1..6
                    List<byte> slots = new List<byte>();
                    slots.Add(Hidpp.Direct);
                    for (byte s = 1; s <= 6; s++) slots.Add(s);
                    foreach (byte slot in slots) ReadSlot(ch, c, slot, list);
                }
            }
            return list;
        }

        private static void ReadSlot(HidChannel ch, HidCol c, byte slot, List<Device> list)
        {
            string key = c.Pid.ToString("x4") + ":" + slot;
            Seen s;
            lock (seen)
            {
                if (!seen.TryGetValue(key, out s))
                {
                    s = new Seen();
                    seen[key] = s;
                }
            }
            if (!s.Found && DateTime.UtcNow - s.EmptyAt < EmptySlotRetry) return;

            int level;
            bool charging;
            string how;
            int rc = Hidpp.ReadBattery(ch, slot, ReplyMs, out level, out charging, out how);
            if (rc == 2 && !s.Found)
            {
                s.EmptyAt = DateTime.UtcNow;
                return;
            }
            if (rc == 1 && !s.Found)
            {
                // somebody is behind the slot but cannot be read right now (asleep): try again soon
                s.EmptyAt = DateTime.UtcNow - EmptySlotRetry + TimeSpan.FromMinutes(1);
                return;
            }

            if (!s.Found)
            {
                string type;
                string name = Hidpp.ReadName(ch, slot, ReplyMs, out type);
                if (name == null) name = c.Product.Length > 0 && slot == Hidpp.Direct ? c.Product : "Logitech device " + slot;
                s.Name = name;
                s.Kind = type.Length > 0 ? type : Kinds.Classify(name);
                if (rc == 0) s.Found = true;
                else return;   // nothing readable and no name yet
            }

            Device d = new Device();
            d.Id = "logi:" + c.Pid.ToString("x4") + ":" + (slot == Hidpp.Direct ? "direct" : slot.ToString()) + ":" + Short(s.Name);
            d.Name = s.Name;
            d.Kind = s.Kind;
            d.Smooth = true;
            d.NoteKey = "note_asleep";
            d.Raw = how.Length > 0 ? how : (rc == 1 ? "device not reachable" : "no answer");
            if (rc == 0)
            {
                d.Level = level;
                d.Charging = charging && level < 100;
                d.Full = charging && level == 100;
            }
            list.Add(d);
        }

        private static string Short(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char ch in name.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                if (sb.Length >= 20) break;
            }
            return sb.ToString();
        }
    }
}
