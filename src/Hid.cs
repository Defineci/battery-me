// Pil Göstergesi - HID plumbing: enumeration of collections and a channel with its own reader thread.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PilGostergesi
{
    internal class HidCol
    {
        public string Path;
        public ushort Vid, Pid;
        public ushort UsagePage, Usage;
        public int InLen, OutLen, FeatLen;
        public string Product = "";
        public string Serial = "";

        public bool Is(ushort vid, ushort page, ushort usage)
        {
            return Vid == vid && UsagePage == page && Usage == usage;
        }

        public string Describe()
        {
            return Vid.ToString("X4") + ":" + Pid.ToString("X4") + " " + UsagePage.ToString("X4") + "/" + Usage.ToString("X4")
                   + " in=" + InLen + " out=" + OutLen + " feat=" + FeatLen + (Product.Length > 0 ? "  " + Product : "");
        }
    }

    internal static class HidEnum
    {
        public static List<HidCol> Enumerate()
        {
            List<HidCol> list = new List<HidCol>();
            try
            {
                Guid g;
                Native.HidD_GetHidGuid(out g);
                IntPtr set = Native.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
                if (set == Native.InvalidHandle || set == IntPtr.Zero) return list;
                try
                {
                    for (int i = 0; i < 512; i++)
                    {
                        Native.SP_DEVICE_INTERFACE_DATA d = new Native.SP_DEVICE_INTERFACE_DATA();
                        d.cbSize = Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA));
                        if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                        string path = GetPath(set, ref d);
                        if (path == null) continue;
                        HidCol c = Describe(path);
                        if (c != null) list.Add(c);
                    }
                }
                finally
                {
                    Native.SetupDiDestroyDeviceInfoList(set);
                }
            }
            catch { }
            return list;
        }

        private static string GetPath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA d)
        {
            int needed;
            Native.SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out needed, IntPtr.Zero);
            if (needed <= 0) return null;
            IntPtr buf = Marshal.AllocHGlobal(needed);
            try
            {
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref d, buf, needed, out needed, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static HidCol Describe(string path)
        {
            IntPtr h = Native.Open(path, 2);   // information only: a handle without access is enough
            if (h == Native.InvalidHandle) return null;
            try
            {
                HidCol c = new HidCol();
                c.Path = path;

                Native.HIDD_ATTRIBUTES a = new Native.HIDD_ATTRIBUTES();
                a.Size = Marshal.SizeOf(typeof(Native.HIDD_ATTRIBUTES));
                if (Native.HidD_GetAttributes(h, ref a))
                {
                    c.Vid = a.VendorID;
                    c.Pid = a.ProductID;
                }

                IntPtr pd;
                if (Native.HidD_GetPreparsedData(h, out pd))
                {
                    Native.HIDP_CAPS caps;
                    if (Native.HidP_GetCaps(pd, out caps) == Native.STATUS_SUCCESS)
                    {
                        c.Usage = caps.Usage;
                        c.UsagePage = caps.UsagePage;
                        c.InLen = caps.InputReportByteLength;
                        c.OutLen = caps.OutputReportByteLength;
                        c.FeatLen = caps.FeatureReportByteLength;
                    }
                    Native.HidD_FreePreparsedData(pd);
                }

                StringBuilder sb = new StringBuilder(128);
                if (Native.HidD_GetProductString(h, sb, 256)) c.Product = sb.ToString().Trim();
                sb = new StringBuilder(128);
                if (Native.HidD_GetSerialNumberString(h, sb, 256)) c.Serial = sb.ToString().Trim();
                return c;
            }
            finally
            {
                Native.CloseHandle(h);
            }
        }
    }

    // What the protocol code needs from a device. Real devices use HidChannel; the tests use fakes.
    internal interface IHidLink
    {
        bool Send(byte[] report);              // output report, first byte = report id
        byte[] Receive(int timeoutMs);         // next input report (first byte = report id) or null
        void Drain();                          // throw away what is queued
    }

    internal interface IFeatureLink
    {
        bool SetFeature(byte[] report);        // first byte = report id
        bool GetFeature(byte[] report);        // report[0] = report id on the way in, filled on the way out
    }

    // Two handles on one collection: a synchronous handle with a read pending blocks writes on that same
    // handle, so reading happens on its own handle and thread, and writes and feature reports use the other.
    internal class HidChannel : IHidLink, IFeatureLink, IDisposable
    {
        private IntPtr hRead = Native.InvalidHandle;
        private IntPtr hWrite = Native.InvalidHandle;
        private Thread reader;
        private volatile bool closing;
        private readonly Queue<byte[]> queue = new Queue<byte[]>();
        private readonly object gate = new object();
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private readonly int inLen;
        private Action<byte[]> tap;

        public readonly HidCol Col;

        private HidChannel(HidCol col, int bufLen)
        {
            Col = col;
            inLen = Math.Max(bufLen, 1);
        }

        public bool IsAlive { get { return reader != null && reader.IsAlive; } }

        // listen: start the reader thread. write: open a second handle with write access.
        // tap: if given, every input report goes to it (on the reader thread) instead of the queue.
        public static HidChannel Open(HidCol col, bool listen, bool write, Action<byte[]> tap = null)
        {
            HidChannel ch = new HidChannel(col, col.InLen);
            ch.tap = tap;
            if (listen)
            {
                ch.hRead = Native.CreateFile(col.Path, Native.GENERIC_READ, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (ch.hRead == Native.InvalidHandle || ch.hRead == IntPtr.Zero) { ch.Dispose(); return null; }
            }
            if (write)
            {
                ch.hWrite = Native.Open(col.Path, 0);
                if (ch.hWrite == Native.InvalidHandle) { ch.Dispose(); return null; }
            }
            if (listen)
            {
                ch.reader = new Thread(new ThreadStart(ch.ReadLoop));
                ch.reader.IsBackground = true;
                ch.reader.Start();
            }
            return ch;
        }

        private void ReadLoop()
        {
            byte[] buf = new byte[inLen];
            while (!closing)
            {
                int n;
                if (!Native.ReadFile(hRead, buf, buf.Length, out n, IntPtr.Zero)) return;
                if (n <= 0) continue;
                byte[] copy = new byte[n];
                Array.Copy(buf, copy, n);
                if (tap != null)
                {
                    try { tap(copy); } catch { }
                    continue;
                }
                lock (gate)
                {
                    queue.Enqueue(copy);
                    while (queue.Count > 64) queue.Dequeue();
                }
                signal.Set();
            }
        }

        public bool Send(byte[] report)
        {
            if (hWrite == Native.InvalidHandle) return false;
            int written;
            return Native.WriteFile(hWrite, report, report.Length, out written, IntPtr.Zero);
        }

        public byte[] Receive(int timeoutMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                lock (gate)
                {
                    if (queue.Count > 0) return queue.Dequeue();
                }
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0 || closing) return null;
                signal.WaitOne(left);
            }
        }

        public void Drain()
        {
            lock (gate) { queue.Clear(); }
        }

        public bool SetFeature(byte[] report)
        {
            if (hWrite == Native.InvalidHandle) return false;
            return Native.HidD_SetFeature(hWrite, report, report.Length);
        }

        public bool GetFeature(byte[] report)
        {
            if (hWrite == Native.InvalidHandle) return false;
            return Native.HidD_GetFeature(hWrite, report, report.Length);
        }

        public void Dispose()
        {
            closing = true;
            signal.Set();
            if (reader != null && hRead != Native.InvalidHandle)
            {
                for (int k = 0; k < 30 && reader.IsAlive; k++)
                {
                    Native.CancelIoEx(hRead, IntPtr.Zero);
                    reader.Join(100);
                }
            }
            if (hRead != Native.InvalidHandle && hRead != IntPtr.Zero) Native.CloseHandle(hRead);
            if (hWrite != Native.InvalidHandle && hWrite != IntPtr.Zero) Native.CloseHandle(hWrite);
            hRead = Native.InvalidHandle;
            hWrite = Native.InvalidHandle;
        }
    }
}
