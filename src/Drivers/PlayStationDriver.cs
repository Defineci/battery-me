// Sony DualSense / DualSense Edge / DualShock 4. The controllers send a stream of input reports with the
// battery in it; the driver only listens (offsets as in Linux hid-playstation.c). Over USB that is all.
// Over Bluetooth a controller starts with a short report that has no battery; asking for its calibration
// report (feature 0x05) moves it to the full report until it is turned off, as Steam and DS4Windows do.
// That has a side effect for old DirectInput games, so it only happens when the user switched on
// "PlayStation over Bluetooth" in the settings.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal static class PsProto
    {
        public struct Reading
        {
            public bool Ok;        // a battery level came out of the frame
            public bool Off;       // the adapter has no controller
            public bool NoLevel;   // this connection gives no level
            public int Level;
            public bool Charging;
        }

        // Each unit is 10 % and means "at least that much".
        public static int Level(int units)
        {
            return Math.Min(100, units * 10 + 5);
        }

        public static Reading ParseDualSense(byte[] f, bool bluetooth)
        {
            Reading r = new Reading();
            int at = bluetooth ? 54 : 53;
            if (f == null || f.Length <= at || f[0] != (bluetooth ? 0x31 : 0x01)) return r;
            int status = f[at];
            int units = status & 0x0F;
            int state = status >> 4;
            if (state == 0x0) { r.Ok = true; r.Level = Level(units); }
            else if (state == 0x1) { r.Ok = true; r.Level = Level(units); r.Charging = true; }
            else if (state == 0x2) { r.Ok = true; r.Level = 100; r.Charging = true; }
            return r;   // anything else is a temperature or charging fault: no trustworthy level
        }

        public static Reading ParseDualShock4(byte[] f, bool bluetooth, bool adapter)
        {
            Reading r = new Reading();
            int at = bluetooth ? 32 : 30;
            if (f == null || f.Length <= at + 1 || f[0] != (bluetooth ? 0x11 : 0x01)) return r;
            // Sony's wireless adapter keeps sending mostly empty reports without a controller; bit 2 of the second status byte is set then.
            if (adapter && !bluetooth && (f[31] & 0x04) != 0) { r.Off = true; return r; }
            int status = f[at];
            int units = status & 0x0F;
            bool cable = (status & 0x10) != 0;
            // A real pad on USB is on its cable, so bit 4 is set. A copy on its own dongle leaves the byte at 0.
            if (!bluetooth && !adapter && status == 0) { r.NoLevel = true; return r; }
            if (!cable)
            {
                r.Ok = true;
                r.Level = Level(Math.Min(units, 10));
            }
            else if (units <= 10)
            {
                r.Ok = true;
                r.Level = Level(units);
                r.Charging = true;
            }
            else if (units == 11)
            {
                r.Ok = true;
                r.Level = 100;
                r.Charging = true;
            }
            return r;
        }
    }

    internal class PlayStationDriver : IDriver
    {
        private const ushort Sony = 0x054C;
        private const string BluetoothHid = "00001124-0000-1000-8000-00805f9b34fb";

        public string Id { get { return "playstation"; } }

        private static bool IsDualSense(ushort pid) { return pid == 0x0CE6 || pid == 0x0DF2; }
        private static bool IsDualShock4(ushort pid) { return pid == 0x05C4 || pid == 0x09CC || pid == 0x0BA0; }

        private static string NameOf(ushort pid)
        {
            if (pid == 0x0DF2) return "DualSense Edge Controller";
            if (pid == 0x0CE6) return "DualSense Controller";
            return "DualShock 4 Controller";
        }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            Dictionary<string, int> count = new Dictionary<string, int>();
            foreach (HidCol c in ctx.Cols)
            {
                if (c.Vid != Sony || c.UsagePage != 0x01 || c.Usage != 0x05) continue;
                bool ds5 = IsDualSense(c.Pid);
                if (!ds5 && !IsDualShock4(c.Pid)) continue;

                bool bt = c.Path.IndexOf(BluetoothHid, StringComparison.OrdinalIgnoreCase) >= 0;
                string kind = c.Pid.ToString("x4") + (bt ? ":bt" : ":usb");
                int n;
                count.TryGetValue(kind, out n);
                count[kind] = n + 1;

                PsProto.Reading r;
                string raw;
                if (!Listen(c, ds5, bt, ctx.Settings.PsBluetoothFull, out r, out raw)) continue;
                if (r.NoLevel) continue;

                Device d = new Device();
                d.Id = "ps:" + kind + ":" + n;
                d.Name = NameOf(c.Pid);
                d.Kind = Kinds.Gamepad;
                d.Smooth = true;
                d.Raw = raw;
                d.NoteKey = "note_asleep";
                if (r.Ok)
                {
                    d.Level = r.Level;
                    d.Charging = r.Charging && r.Level < 100;
                    d.Full = r.Charging && r.Level == 100;
                    d.Approx = true;   // 10 % steps
                }
                list.Add(d);
            }
            return list;
        }

        // true: the controller is there (r says whether a level came out)
        private static bool Listen(HidCol c, bool ds5, bool bt, bool allowFullReport, out PsProto.Reading result, out string raw)
        {
            result = new PsProto.Reading();
            raw = "";
            using (HidChannel ch = HidChannel.Open(c, true, bt && allowFullReport))
            {
                if (ch == null) { raw = "could not open"; return false; }
                DateTime end = DateTime.UtcNow.AddMilliseconds(1500);
                bool asked = false;
                int frames = 0;
                while (DateTime.UtcNow < end)
                {
                    byte[] f = ch.Receive(100);
                    if (f == null) continue;
                    frames++;
                    PsProto.Reading r = ds5 ? PsProto.ParseDualSense(f, bt) : PsProto.ParseDualShock4(f, bt, c.Pid == 0x0BA0);
                    if (r.Off) { raw = "adapter has no controller"; return true; }
                    if (r.NoLevel) { result = r; return true; }
                    if (r.Ok)
                    {
                        result = r;
                        raw = "report 0x" + f[0].ToString("X2") + " len " + f.Length;
                        return true;
                    }
                    if (bt && f[0] == 0x01 && !asked && allowFullReport)
                    {
                        asked = true;
                        // Windows wants a buffer as long as the longest feature report of the collection
                        byte[] feat = new byte[Math.Max(41, c.FeatLen)];
                        feat[0] = 0x05;
                        ch.GetFeature(feat);
                    }
                }
                raw = frames == 0 ? "no reports (controller off?)" : "no battery in " + frames + " reports" + (bt && !allowFullReport ? " (Bluetooth full report is off)" : "");
                return true;
            }
        }
    }
}
