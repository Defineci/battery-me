// MCHOSE X9 headset on its USB dongle (3837:6045, interface FF90): the query "55 65 01" is answered
// with "55 65 <battery %> <status>". The answer 0 means the headset is asleep or off.
// Status as MCHOSE's own web software reads it (via Battery Hub): 2 on battery, 3 charging, 4 full, 26 asleep.
// This is the code of PilGostergesi 2.5, which was verified on the owner's headset; only the
// plumbing around it changed.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace PilGostergesi
{
    internal class X9Driver : IDriver
    {
        public string Id { get { return "x9"; } }

        private static bool IsEcho(byte[] b)
        {
            if (b[2] != 0x01) return false;
            for (int i = 3; i < b.Length; i++)
            {
                if (b[i] != 0) return false;
            }
            return true;
        }

        private static void CancelReader(Thread t, IntPtr hRead)
        {
            for (int k = 0; k < 30 && t.IsAlive; k++)
            {
                Native.CancelIoEx(hRead, IntPtr.Zero);
                t.Join(100);
            }
        }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            HidCol x9 = null;
            foreach (HidCol c in ctx.Cols)
            {
                if (c.Vid == 0x3837 && c.UsagePage == 0xFF90 && c.Usage == 0x01 && c.InLen == 64 && c.OutLen == 64) { x9 = c; break; }
            }
            if (x9 == null) return list;

            Device head = new Device();
            head.Id = "x9";
            head.Name = "MCHOSE X9";
            head.Kind = Kinds.Headphones;
            head.Smooth = true;
            string raw;
            int status;
            head.Level = Query(x9, out raw, out status);
            head.Charging = head.Level >= 0 && status == 3;
            head.Full = head.Level >= 0 && status == 4;
            head.Raw = raw;
            head.NoteKey = "note_off";
            list.Add(head);
            return list;
        }

        // The level a "55 65" answer carries, or -1. An unknown status byte is ignored, not rejected.
        public static int Level(byte[] resp)
        {
            if (resp == null || resp.Length < 4 || resp[3] == 26) return -1;
            return resp[2] >= 1 && resp[2] <= 100 ? resp[2] : -1;
        }

        private static int Query(HidCol c, out string raw, out int status)
        {
            status = 0;
            raw = "could not open the interface";
            // Separate handles for reading and writing: a pending read on a synchronous handle blocks writes.
            IntPtr hRead = Native.CreateFile(c.Path, Native.GENERIC_READ, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            IntPtr hWrite = Native.CreateFile(c.Path, Native.GENERIC_READ | Native.GENERIC_WRITE, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (hRead == Native.InvalidHandle || hWrite == Native.InvalidHandle)
            {
                if (hRead != Native.InvalidHandle) Native.CloseHandle(hRead);
                if (hWrite != Native.InvalidHandle) Native.CloseHandle(hWrite);
                return -1;
            }

            int result = -1;
            StringBuilder frames = new StringBuilder();
            try
            {
                for (int attempt = 0; attempt < 3 && result < 0; attempt++)
                {
                    byte[] query = new byte[64];
                    query[0] = 0x55;
                    query[1] = 0x65;
                    query[2] = 0x01;

                    byte[] resp = null;
                    IntPtr hr = hRead;
                    Thread reader = new Thread(new ThreadStart(delegate ()
                    {
                        byte[] buf = new byte[64];
                        for (int k = 0; k < 8; k++)
                        {
                            int n;
                            if (!Native.ReadFile(hr, buf, buf.Length, out n, IntPtr.Zero)) return;
                            if (n >= 4 && buf[0] == 0x55 && buf[1] == 0x65 && !IsEcho(buf))
                            {
                                resp = (byte[])buf.Clone();
                                return;
                            }
                        }
                    }));
                    reader.IsBackground = true;
                    reader.Start();
                    Thread.Sleep(150);

                    int written;
                    if (!Native.WriteFile(hWrite, query, query.Length, out written, IntPtr.Zero))
                    {
                        CancelReader(reader, hRead);
                        if (frames.Length == 0) frames.Append("write failed");
                        break;
                    }
                    reader.Join(2000);
                    CancelReader(reader, hRead);

                    if (frames.Length > 0) frames.Append(" | ");
                    if (resp != null)
                    {
                        frames.Append(BitConverter.ToString(resp, 0, 8));
                        result = Level(resp);
                        if (result >= 0) status = resp[3];
                    }
                    else
                    {
                        frames.Append("no answer");
                    }
                    if (result < 0) Thread.Sleep(500);
                }
            }
            finally
            {
                Native.CloseHandle(hRead);
                Native.CloseHandle(hWrite);
            }
            raw = frames.Length > 0 ? frames.ToString() : "no answer";
            return result;
        }
    }
}
