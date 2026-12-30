// Delux M800 Pro mouse on its USB receiver (248A:5B2F, vendor collection FF00/01, 33-byte feature report).
// The vendor driver's own protocol:
//  - command: feature report 0C 01 20 00 <sequence> 00 ...   (HidD_SetFeature)
//  - after ~30 ms read the answer with HidD_GetFeature; byte [6] != 0 means the data is ready
//  - valid answer: [2]=0x20, [3]=0, [8..11]="M802"; battery = [18]; state = [19] (0 normal, 1 charging, 2 full)
// This is the code of PilGostergesi 2.5, which works on the owner's mouse.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace PilGostergesi
{
    internal class DeluxDriver : IDriver
    {
        public string Id { get { return "delux"; } }

        private static byte mouseSeq = 0x40;
        private static int lastOnBattery = -1;
        private static byte[] prevReport;

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            HidCol mouse = null;
            foreach (HidCol c in ctx.Cols)
            {
                if (c.Vid == 0x248A && (c.Pid == 0x5B2F || c.Pid == 0x5B2E) && c.UsagePage == 0xFF00 && c.Usage == 0x01 && c.FeatLen == 33) { mouse = c; break; }
            }
            if (mouse == null) return list;

            Device ms = new Device();
            ms.Id = "delux";
            ms.Name = "Delux M800 Pro";
            ms.Kind = Kinds.Mouse;
            ms.Smooth = true;
            ms.NoteKey = "note_asleep";
            int state;
            string raw;
            ms.Level = Query(mouse, out state, out raw);
            ms.Raw = raw;
            ms.Charging = state == 1;
            ms.Full = state == 2;
            list.Add(ms);
            return list;
        }

        // On the charger these mice can say 100 whatever the level is (reported for HaloBattery #792, handled
        // the same way in Battery Hub), so the last level from before the cable is kept until the mouse says full.
        public static int Adjust(int level, int state, ref int last)
        {
            if (state == 2) { last = 100; return 100; }
            if (state == 1 && level == 100 && last >= 0) return last;
            if (level >= 1 && level <= 100) last = level;
            return level;
        }

        // Writes a line whenever any byte of the report changes, so a falling battery shows which byte moved.
        private static void LogReport(byte[] rep)
        {
            try
            {
                string changed = "";
                bool first = prevReport == null || prevReport.Length != rep.Length;
                if (!first)
                {
                    for (int i = 0; i < rep.Length; i++)
                    {
                        if (rep[i] != prevReport[i]) changed += " #" + i + ":" + prevReport[i] + "->" + rep[i];
                    }
                    if (changed.Length == 0) return;
                }
                prevReport = (byte[])rep.Clone();

                string path = AppPaths.File("mouse-kayit.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if (File.Exists(path) && new FileInfo(path).Length > 200000) File.Delete(path);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + BitConverter.ToString(rep)
                              + (first ? "  (first reading)" : "  changed:" + changed);
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private static int Query(HidCol c, out int state, out string raw)
        {
            state = 0;
            raw = "could not open the interface";
            IntPtr h = Native.Open(c.Path, 0);   // needs write access
            if (h == Native.InvalidHandle) return -1;
            try
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    byte[] cmd = new byte[c.FeatLen];
                    cmd[0] = 12;
                    cmd[1] = 0x01;
                    cmd[2] = 0x20;
                    cmd[3] = 0;
                    cmd[4] = mouseSeq++;
                    if (!Native.HidD_SetFeature(h, cmd, cmd.Length))
                    {
                        raw = "write failed";
                        return -1;
                    }

                    Thread.Sleep(30 + attempt * 60);

                    byte[] rep = new byte[c.FeatLen];
                    for (int i = 1; i < rep.Length; i++) rep[i] = 0xFF;
                    rep[0] = 12;
                    if (!Native.HidD_GetFeature(h, rep, rep.Length))
                    {
                        raw = "read failed";
                        return -1;
                    }
                    raw = BitConverter.ToString(rep, 0, 24);

                    if (!IsValid(rep))
                    {
                        raw = "invalid answer: " + raw;
                        continue;
                    }

                    LogReport(rep);
                    int level = rep[18];
                    int st = rep[19];
                    if (st != 2 && (level < 1 || level > 100))
                    {
                        raw = raw + " (out of range)";
                        return -1;
                    }
                    level = Adjust(level, st, ref lastOnBattery);
                    state = st;
                    return level;
                }
                return -1;
            }
            finally
            {
                Native.CloseHandle(h);
            }
        }

        public static bool IsValid(byte[] rep)
        {
            return rep.Length > 19 && rep[2] == 0x20 && rep[3] == 0 && rep[6] != 0
                   && rep[8] == 0x4D && rep[9] == 0x38 && rep[10] == 0x30 && rep[11] == 0x32;
        }
    }
}
