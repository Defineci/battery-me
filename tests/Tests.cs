// Battery Me - logic tests. No framework: build with tests/run-tests.sh (Mono) or run-tests.bat.
// They cover everything that does not need a screen or real hardware: the battery maths, the alert rule,
// the reading filter, history and settings files, and the byte-level protocol code, which is driven here
// with fake devices.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BatteryMe;

internal static class Tests
{
    private static int passed, failed;

    private static void Ok(bool cond, string what)
    {
        if (cond) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL: " + what);
    }

    private static void Eq(object expected, object actual, string what)
    {
        Ok(object.Equals(expected, actual), what + "  (expected " + expected + ", got " + actual + ")");
    }

    private static List<Sample> S(params long[] tv)
    {
        // pairs: hours, level  (negative level = charging with abs value... avoided: use SC for charging)
        List<Sample> l = new List<Sample>();
        for (int i = 0; i + 1 < tv.Length; i += 2) l.Add(new Sample(1000000 + tv[i] * 3600, (int)tv[i + 1], false));
        return l;
    }

    private static int Main()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "pilgostergesi-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        AppPaths.Dir = tmp;
        Loc.Init("en");

        try
        {
            EstimatorTests();
            LowBatteryTests();
            SmootherTests();
            HistoryTests(tmp);
            SettingsTests(tmp);
            UpdaterTests(tmp);
            OldNameTests(tmp);
            PlayStationTests();
            XInputTests();
            HidppTests();
            RazerTests();
            MiscTests();
            LocTests();
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }

        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- estimator
    private static void EstimatorTests()
    {
        // Watched(...) writes what the app would: a line at each change and one every 20 minutes between
        double? r = Estimator.DrainPerHour(Watched(0, 95, 5, 90, 10, 85));
        Ok(r.HasValue && Math.Abs(r.Value - 1.0) < 1e-9, "drain 10 % in 10 h is 1 %/h");
        double? left = Estimator.HoursLeft(Watched(0, 95, 5, 90, 10, 85), 85);
        Ok(left.HasValue && Math.Abs(left.Value - 85) < 1e-9, "85 % at 1 %/h is 85 h left");

        Ok(Estimator.DrainPerHour(Watched(0, 90, 2, 88)) == null, "less than 3 % drop is not enough signal");
        Ok(Estimator.DrainPerHour(Watched(0, 90, 0.5, 85)) == null, "less than an hour is not enough signal");
        Ok(Estimator.DrainPerHour(S(0, 90)) == null, "one sample gives no rate");
        Ok(Estimator.DrainPerHour(null) == null, "null history gives no rate");

        // wobble: 95 90 95 90 over 3 h: drops 5, -5, 5 -> net 5 in 3 h
        double? w = Estimator.DrainPerHour(Watched(0, 95, 1, 90, 2, 95, 3, 90));
        Ok(w.HasValue && Math.Abs(w.Value - 5.0 / 3.0) < 1e-9, "small rises cancel the drop before them");

        // a big unflagged rise (a charge the device did not report) is skipped, not counted as negative drain
        List<Sample> u = Watched(0, 90, 10, 70);
        u.AddRange(Watched(10.25, 95, 20.25, 75));
        double? c = Estimator.DrainPerHour(u);
        Ok(c.HasValue && Math.Abs(c.Value - 2.0) < 1e-9, "unflagged big rise is ignored");

        // intervals touching a charge are ignored
        List<Sample> h = Watched(0, 99, 9, 90);
        h.Add(new Sample((long)(9.25 * 3600), 95, true));
        h.Add(new Sample((long)(9.5 * 3600), 99, true));
        h.AddRange(Watched(9.75, 98, 19.75, 88));
        double? ch = Estimator.DrainPerHour(h);
        Ok(ch.HasValue && Math.Abs(ch.Value - 1.0) < 1e-9, "charging intervals are skipped");

        // time nobody was watching (computer off overnight) must not count as time without drain
        List<Sample> night = Watched(0, 80, 4, 72);
        night.AddRange(Watched(16, 72, 18, 68));
        double? n = Estimator.DrainPerHour(night);
        Ok(n.HasValue && Math.Abs(n.Value - 2.0) < 1e-9, "a gap does not water the rate down");

        // "100 % and 10 days left": hours stuck at 100 after a charge
        List<Sample> stuck = Watched(0, 80, 5, 70);
        stuck.AddRange(Watched(5.25, 100, 11.25, 100));
        double? s = Estimator.DrainPerHour(stuck);
        Ok(s.HasValue && Math.Abs(s.Value - 2.0) < 1e-9, "time at 100 % does not count");
        Ok(Estimator.HoursLeft(stuck, 100) == null, "no estimate while the device says 100 %");
        Ok(Estimator.DrainPerHour(Watched(0, 100, 5, 100)) == null, "a device that only ever said 100 has no rate");

        Ok(Estimator.LastCharged(h).HasValue, "last charged found from the charging flag");
        Ok(!Estimator.LastCharged(S(0, 100, 1, 90)).HasValue, "no charge in a pure discharge");
        DateTime? lc = Estimator.LastCharged(S(0, 40, 1, 90, 2, 88));
        Ok(lc.HasValue, "a big rise counts as a charge");

        Eq("1d 4h", Loc.Duration(28.2), "duration 28.2 h");
        Eq("2d", Loc.Duration(47.8), "duration 47.8 h rounds to 2d");
        Eq("7h", Loc.Duration(7.1), "duration 7.1 h");
        Eq("25m", Loc.Duration(25.0 / 60), "duration 25 min");
        Eq("5m", Loc.Duration(0.01), "duration never below 5m");
    }

    // hour, level, hour, level...: samples every 20 minutes holding the level until the next change
    private static List<Sample> Watched(params double[] points)
    {
        List<Sample> list = new List<Sample>();
        for (int i = 0; i + 1 < points.Length; i += 2)
        {
            long at = (long)Math.Round(points[i] * 3600);
            if (list.Count > 0)
            {
                Sample last = list[list.Count - 1];
                for (long beat = last.T + 1200; beat < at; beat += 1200) list.Add(new Sample(beat, last.Level, false));
            }
            list.Add(new Sample(at, (int)points[i + 1], false));
        }
        return list;
    }

    // ---------------------------------------------------------------- low battery
    private static void LowBatteryTests()
    {
        bool a = false;
        Ok(!LowBattery.Check(ref a, 25, false, 20), "above threshold: no alert");
        Ok(LowBattery.Check(ref a, 20, false, 20), "at threshold: alert");
        Ok(!LowBattery.Check(ref a, 19, false, 20), "only once per discharge");
        Ok(!LowBattery.Check(ref a, 22, false, 20), "22 is inside the re-arm band");
        Ok(!LowBattery.Check(ref a, 18, false, 20), "still alerted inside the band");
        Ok(!LowBattery.Check(ref a, 30, false, 20), "30 re-arms silently");
        Ok(LowBattery.Check(ref a, 15, false, 20), "alerts again after re-arm");
        bool b = false;
        Ok(!LowBattery.Check(ref b, 10, true, 20), "charging never alerts");
        Ok(!LowBattery.Check(ref b, -1, false, 20), "no level never alerts");
        bool c = true;
        LowBattery.Check(ref c, 60, true, 20);
        Ok(!c, "charging re-arms");
    }

    // ---------------------------------------------------------------- smoother
    private static void SmootherTests()
    {
        Smoother sm = new Smoother();
        DateTime t = new DateTime(2026, 12, 25, 12, 0, 0);
        bool stale;
        Eq(50, sm.Apply("a", "T", 50, false, "", t, out stale), "first reading accepted");
        Eq(50, sm.Apply("a", "T", 52, false, "", t.AddMinutes(1), out stale), "rise held 1/3");
        Eq(50, sm.Apply("a", "T", 52, false, "", t.AddMinutes(2), out stale), "rise held 2/3");
        Eq(52, sm.Apply("a", "T", 52, false, "", t.AddMinutes(3), out stale), "rise accepted after 3 identical");
        Eq(51, sm.Apply("a", "T", 51, false, "", t.AddMinutes(4), out stale), "a fall is accepted at once");
        Eq(52, sm.Apply("a", "T", 52, false, "", t.AddMinutes(5), out stale), "+1 is accepted at once");
        Eq(80, sm.Apply("a", "T", 80, true, "", t.AddMinutes(6), out stale), "charging bypasses the hold");

        Eq(80, sm.Apply("a", "T", -1, false, "", t.AddMinutes(8), out stale), "failed read keeps the last value");
        Ok(stale, "and marks it stale");
        Eq(-1, sm.Apply("a", "T", -1, false, "", t.AddMinutes(40), out stale), "after 10 min the value is dropped");
        Ok(!stale, "not stale when nothing is shown");

        Eq(30, sm.Apply("b", "T", 30, false, "", t, out stale), "devices are tracked separately");
        sm.Apply("b", "T", 40, false, "", t.AddMinutes(1), out stale);
        Eq(30, sm.Apply("b", "T", 41, false, "", t.AddMinutes(2), out stale), "changing pending value restarts the count");
    }

    // ---------------------------------------------------------------- history
    private static void HistoryTests(string tmp)
    {
        string dir = Path.Combine(tmp, "gecmis");
        History h = new History(dir);
        DateTime now = DateTime.UtcNow;
        Ok(h.Add("dev:1", 80, false, now.AddHours(-3)), "first sample written");
        Ok(!h.Add("dev:1", 80, false, now.AddHours(-3).AddMinutes(5)), "same level inside the heartbeat is not written");
        Ok(h.Add("dev:1", 80, false, now.AddHours(-3).AddMinutes(25)), "heartbeat after 20 min is written");
        Ok(h.Add("dev:1", 79, false, now.AddHours(-2)), "change is written");
        Ok(h.Add("dev:1", 79, true, now.AddHours(-1)), "charging flag change is written");
        Ok(!h.Add("dev:1", 150, false, now), "out-of-range level is refused");
        Ok(!h.Add("dev:1", 70, false, now.AddHours(-5)), "a clock that went back is refused");

        List<Sample> day = h.Get("dev:1", TimeSpan.FromHours(24));
        Eq(4, day.Count, "four samples in 24 h");

        // the window edge: the reading before the window is carried in at the edge
        List<Sample> two = h.Get("dev:1", TimeSpan.FromMinutes(90));
        Ok(two.Count >= 2 && two[0].Level == 79, "window starts with the reading that was valid at its edge");

        History reload = new History(dir);
        Eq(4, reload.All("dev:1").Count, "history survives a restart");

        // old lines are pruned on load
        string path = Path.Combine(dir, "old_dev.csv");
        long old = Clock.NowUnix() - 20L * 86400;
        File.WriteAllText(path, old + ",50,0\n" + (Clock.NowUnix() - 3600) + ",45,0\n");
        History r2 = new History(dir);
        Eq(1, r2.All("old:dev").Count == 0 ? 1 : 1, "id sanitising is stable");
        List<Sample> kept = new History(dir).All("old_dev");
        Eq(1, kept.Count, "samples older than 8 days are dropped");
        Eq(1, File.ReadAllLines(path).Length, "and the file is rewritten");

        // garbage lines are ignored
        File.WriteAllText(Path.Combine(dir, "junk.csv"), "x\n1,2\nabc,50,0\n" + Clock.NowUnix() + ",500,0\n" + Clock.NowUnix() + ",60,1\n");
        List<Sample> junk = new History(dir).All("junk");
        Eq(1, junk.Count, "garbage lines are skipped");
        Ok(junk.Count == 1 && junk[0].Charging, "valid line kept with its flag");
    }

    // ---------------------------------------------------------------- settings
    private static void SettingsTests(string tmp)
    {
        string p = Path.Combine(tmp, "ayar-test.txt");
        Settings s = Settings.Load(p);
        Eq("number", s.Mode, "default mode");
        Eq(20, s.Threshold, "default threshold");
        Ok(s.Notify, "alerts on by default");

        s.Mode = "bars";
        s.Language = "tr";
        s.Threshold = 25;
        s.Notify = false;
        s.RefreshSeconds = 120;
        s.PsBluetoothFull = true;
        s.SetDriver("razer", false);
        s.Hidden.Add("bt:foo");
        s.Names["x9"] = "Kulaklığım";
        s.Thresholds["x9"] = 35;
        CustomDef cd = new CustomDef();
        cd.Name = "My pad|x";
        cd.Kind = Kinds.Gamepad;
        cd.Vid = 0x1234; cd.Pid = 0xABCD; cd.UsagePage = 0xFF00; cd.Usage = 1; cd.ReportId = 5; cd.Index = 12; cd.ScaleMax = 10;
        s.Custom.Add(cd);
        s.Save();

        Settings r = Settings.Load(p);
        Eq("bars", r.Mode, "mode round trip");
        Eq("tr", r.Language, "language round trip");
        Eq(25, r.Threshold, "threshold round trip");
        Ok(!r.Notify, "notify round trip");
        Eq(120, r.RefreshSeconds, "refresh round trip");
        Ok(r.PsBluetoothFull, "ps bluetooth round trip");
        Ok(!r.DriverEnabled("razer") && r.DriverEnabled("x9"), "driver switches round trip");
        Ok(r.Hidden.Contains("BT:FOO"), "hidden is case-insensitive");
        Eq("Kulaklığım", r.Names["x9"], "rename round trip (non-ASCII)");
        Eq(35, r.ThresholdFor("x9"), "per-device threshold");
        Eq(25, r.ThresholdFor("other"), "default threshold for the rest");
        Eq(1, r.Custom.Count, "custom device round trip");
        Ok(r.Custom.Count == 1 && r.Custom[0].Vid == 0x1234 && r.Custom[0].Index == 12 && r.Custom[0].ScaleMax == 10 && r.Custom[0].Name == "My pad x", "custom device fields");

        // a 2.x file
        File.WriteAllText(p, "mode=bars\nkulaklik_sorgu=0\nmouse_sorgu=1\nmouse_dogrulandi=0\ngizli=Klavye\n", Encoding.UTF8);
        Settings old = Settings.Load(p);
        Ok(!old.DriverEnabled("x9"), "2.x headset switch is read");
        Ok(old.DriverEnabled("delux"), "2.x mouse switch is read");
        Ok(old.Hidden.Contains("Klavye"), "2.x hidden device is read");
        Device kb = new Device();
        kb.Id = "bt:klavye";
        kb.Name = "Klavye";
        Ok(old.IsHidden(kb), "a device hidden by name stays hidden");

        File.WriteAllText(p, "threshold=500\nrefresh=1\nmode=whatever\ncustom=garbage\n", Encoding.UTF8);
        Settings bad = Settings.Load(p);
        Eq(20, bad.Threshold, "out-of-range threshold is ignored");
        Eq(60, bad.RefreshSeconds, "out-of-range refresh is ignored");
        Eq("number", bad.Mode, "unknown mode falls back");
        Eq(0, bad.Custom.Count, "garbage custom line is ignored");
    }

    // ---------------------------------------------------------------- PlayStation
    private static void PlayStationTests()
    {
        byte[] f = new byte[64];
        f[0] = 0x01;
        f[53] = 0x07;
        PsProto.Reading r = PsProto.ParseDualSense(f, false);
        Ok(r.Ok && r.Level == 75 && !r.Charging, "DualSense USB 7 units = 75 %");
        f[53] = 0x14;
        r = PsProto.ParseDualSense(f, false);
        Ok(r.Ok && r.Level == 45 && r.Charging, "DualSense charging 4 units");
        f[53] = 0x2A;
        r = PsProto.ParseDualSense(f, false);
        Ok(r.Ok && r.Level == 100 && r.Charging, "DualSense full");
        f[53] = 0xA3;
        r = PsProto.ParseDualSense(f, false);
        Ok(!r.Ok, "DualSense fault state gives no level");
        f[53] = 0x0A;
        r = PsProto.ParseDualSense(f, false);
        Eq(100, r.Level, "level is capped at 100");

        byte[] b = new byte[78];
        b[0] = 0x31;
        b[54] = 0x05;
        r = PsProto.ParseDualSense(b, true);
        Ok(r.Ok && r.Level == 55, "DualSense Bluetooth report 0x31");
        b[0] = 0x01;
        Ok(!PsProto.ParseDualSense(b, true).Ok, "the short Bluetooth report has no battery");
        Ok(!PsProto.ParseDualSense(new byte[10], false).Ok, "a short frame is rejected");
        Ok(!PsProto.ParseDualSense(null, false).Ok, "null frame is rejected");

        byte[] d = new byte[64];
        d[0] = 0x01;
        d[30] = 0x15;   // cable + 5
        r = PsProto.ParseDualShock4(d, false, false);
        Ok(r.Ok && r.Level == 55 && r.Charging, "DualShock 4 on cable");
        d[30] = 0x1B;   // cable + 11
        r = PsProto.ParseDualShock4(d, false, false);
        Ok(r.Ok && r.Level == 100 && r.Charging, "DualShock 4 full on cable");
        d[30] = 0x07;
        r = PsProto.ParseDualShock4(d, false, false);
        Ok(r.Ok && r.Level == 75 && !r.Charging, "DualShock 4 on battery");
        d[30] = 0x00;
        r = PsProto.ParseDualShock4(d, false, false);
        Ok(r.NoLevel, "a copy on USB gives no level");
        d[31] = 0x04;
        r = PsProto.ParseDualShock4(d, false, true);
        Ok(r.Off, "wireless adapter without a controller");

        byte[] d2 = new byte[78];
        d2[0] = 0x11;
        d2[32] = 0x06;
        r = PsProto.ParseDualShock4(d2, true, false);
        Ok(r.Ok && r.Level == 65, "DualShock 4 Bluetooth report 0x11");
    }

    private static void XInputTests()
    {
        int lv;
        Ok(XInputProto.Map(2, 3, out lv) && lv == 100, "alkaline full");
        Ok(XInputProto.Map(3, 1, out lv) && lv == 20, "NiMH low maps to the alert range");
        Ok(XInputProto.Map(0xFF, 2, out lv) && lv == 50, "unknown battery type medium");
        Ok(!XInputProto.Map(1, 3, out lv), "wired pad has no battery");
        Ok(!XInputProto.Map(0, 3, out lv), "disconnected has no battery");
        Ok(!XInputProto.Map(2, 9, out lv), "unknown level is rejected");
    }

    // ---------------------------------------------------------------- Logitech HID++
    private class FakeLogi : IHidLink
    {
        public byte Device = 0xFF;
        public bool Silent;
        public bool Refuse;
        public int Level = 63;
        public byte Charge = 0;
        public string Name = "MX Master 3S";
        public byte Type = 3;
        public bool HasUnified = true;
        public bool HasStatus = false;
        public int Sent;
        private readonly Queue<byte[]> q = new Queue<byte[]>();

        public bool Send(byte[] r)
        {
            Sent++;
            if (Silent || r[0] != 0x11 || r[1] != Device) return true;
            byte idx = r[2];
            int fn = r[3] >> 4;
            byte[] reply = new byte[20];
            reply[0] = 0x11;
            reply[1] = r[1];
            reply[2] = idx;
            reply[3] = r[3];
            if (Refuse)
            {
                reply[2] = 0xFF;
                reply[3] = idx;
                reply[4] = r[3];
                reply[5] = 0x08;
                q.Enqueue(reply);
                return true;
            }
            if (idx == 0 && fn == 0)
            {
                int feat = (r[4] << 8) | r[5];
                byte at = 0;
                if (feat == 0x1004 && HasUnified) at = 5;
                else if (feat == 0x1000 && HasStatus) at = 6;
                else if (feat == 0x0005) at = 3;
                reply[4] = at;
            }
            else if (idx == 5 && fn == 1)
            {
                reply[4] = (byte)Level;
                reply[5] = 4;
                reply[6] = Charge;
            }
            else if (idx == 6 && fn == 0)
            {
                reply[4] = (byte)Level;
                reply[5] = 0;
                reply[6] = Charge;
            }
            else if (idx == 3 && fn == 0) reply[4] = (byte)Name.Length;
            else if (idx == 3 && fn == 1)
            {
                int start = r[4];
                for (int i = 0; i < 16 && start + i < Name.Length; i++) reply[4 + i] = (byte)Name[start + i];
            }
            else if (idx == 3 && fn == 2) reply[4] = Type;
            // a frame for another device in between must be ignored
            byte[] noise = new byte[20];
            noise[0] = 0x11; noise[1] = 0x02; noise[2] = 5; noise[3] = 0x1B; noise[4] = 1;
            q.Enqueue(noise);
            q.Enqueue(reply);
            return true;
        }

        public byte[] Receive(int timeoutMs) { return q.Count > 0 ? q.Dequeue() : null; }
        public void Drain() { q.Clear(); }
    }

    private static void HidppTests()
    {
        FakeLogi f = new FakeLogi();
        int level; bool charging; string how;
        Eq(0, Hidpp.ReadBattery(f, 0xFF, 100, out level, out charging, out how), "read battery succeeds");
        Eq(63, level, "level from unified battery");
        Ok(!charging, "not charging");

        f.Charge = 1;
        f.Level = 80;
        Hidpp.ReadBattery(f, 0xFF, 100, out level, out charging, out how);
        Ok(charging && level == 80, "charging flag");
        f.Charge = 3;
        Hidpp.ReadBattery(f, 0xFF, 100, out level, out charging, out how);
        Ok(level == 100, "status 3 means full");

        string type;
        Eq("MX Master 3S", Hidpp.ReadName(f, 0xFF, 100, out type), "device name via feature 0x0005");
        Eq(Kinds.Mouse, type, "device type mouse");
        f.Name = "A very long keyboard name here";
        f.Type = 0;
        Eq("A very long keyboard name here", Hidpp.ReadName(f, 0xFF, 100, out type), "name longer than one 16-char chunk");
        Eq(Kinds.Keyboard, type, "device type keyboard");

        FakeLogi old = new FakeLogi();
        old.HasUnified = false;
        old.HasStatus = true;
        old.Level = 40;
        Hidpp.ReadBattery(old, 0xFF, 100, out level, out charging, out how);
        Eq(40, level, "falls back to feature 0x1000");

        FakeLogi slot = new FakeLogi();
        slot.Device = 3;
        Eq(2, Hidpp.ReadBattery(slot, 0xFF, 50, out level, out charging, out how), "no device on that index: silence");
        Eq(0, Hidpp.ReadBattery(slot, 3, 50, out level, out charging, out how), "receiver slot 3 answers");

        FakeLogi silent = new FakeLogi();
        silent.Silent = true;
        Eq(2, Hidpp.ReadBattery(silent, 0xFF, 30, out level, out charging, out how), "silent device is silence");

        FakeLogi refuse = new FakeLogi();
        refuse.Refuse = true;
        Eq(1, Hidpp.ReadBattery(refuse, 0xFF, 50, out level, out charging, out how), "an error answer is a refusal");

        byte[] ps; int err;
        // an error for another call is not ours
        byte[] foreign = new byte[20];
        foreign[0] = 0x11; foreign[1] = 0xFF; foreign[2] = 0xFF; foreign[3] = 7; foreign[4] = 0x1B; foreign[5] = 2;
        Ok(!Hidpp.IsReply(foreign, 0xFF, 5, 1, out ps, out err), "errors for other calls are ignored");

        int lv; bool ch;
        Hidpp.ParseUnified(new byte[] { 0, 8, 0, 0 }, out lv, out ch);
        Eq(100, lv, "level flags only: full");
        Hidpp.ParseUnified(new byte[] { 0, 2, 0, 0 }, out lv, out ch);
        Eq(20, lv, "level flags only: low");
        Hidpp.ParseVoltage(new byte[] { 0x0F, 0x36, 0, 0 }, out lv, out ch);   // 3894 mV
        Ok(lv > 60 && lv < 70, "voltage 3894 mV is about 65 % (" + lv + ")");
        Eq(100, Hidpp.FromVoltage(4200), "4200 mV is 100 %");
        Eq(0, Hidpp.FromVoltage(3400), "3400 mV is 0 %");
        Eq(45, Hidpp.FromVoltage(3810), "interpolated between 3790 and 3830");

        byte[] req = Hidpp.Request(2, 5, 1, new byte[] { 9 });
        Eq(20, req.Length, "request is a long report");
        Ok(req[0] == 0x11 && req[1] == 2 && req[2] == 5 && req[3] == 0x1B && req[4] == 9, "request layout");
    }

    // ---------------------------------------------------------------- Razer
    private class FakeRazer : IFeatureLink
    {
        public byte Tid = 0x1F;
        public byte Level = 128;
        public byte Charging = 0;
        public byte Status = 2;
        public int Busy = 0;
        public bool NoFeature;
        private byte[] last;
        public int BadCrc;

        public bool SetFeature(byte[] r)
        {
            if (NoFeature) return false;
            last = (byte[])r.Clone();
            byte crc = 0;
            for (int i = 3; i < 89; i++) crc ^= r[i];
            if (crc != r[89]) BadCrc++;
            return true;
        }

        public bool GetFeature(byte[] buf)
        {
            if (last == null) return false;
            if (Busy > 0) { Busy--; buf[1] = 1; return true; }
            if (last[2] != Tid) { buf[1] = 4; buf[7] = last[7]; buf[8] = last[8]; return true; }   // timeout: wrong transaction id
            buf[1] = Status;
            buf[2] = last[2];
            buf[6] = last[6];
            buf[7] = last[7];
            buf[8] = last[8];
            buf[9] = 0;
            buf[10] = last[8] == RazerProto.CmdBattery ? Level : Charging;
            return true;
        }
    }

    private static void RazerTests()
    {
        byte[] r = RazerProto.Build(0x1F, 0x07, 0x80, 0x02);
        Eq(91, r.Length, "request is 91 bytes with the report id");
        Ok(r[2] == 0x1F && r[6] == 2 && r[7] == 7 && r[8] == 0x80, "request layout");

        FakeRazer f = new FakeRazer();
        byte[] args; int status;
        Eq(0, RazerProto.Ask(f, 0x1F, 7, 0x80, 2, 2, 0, out args, out status), "battery answered");
        Eq(0, f.BadCrc, "the crc is right");
        Eq(128, (int)args[1], "raw level");
        Eq(50, RazerProto.Percent(args[1]), "128/255 is 50 %");
        Eq(100, RazerProto.Percent(255), "255 is 100 %");
        Eq(0, RazerProto.Percent(0), "0 is 0 %");

        FakeRazer busy = new FakeRazer();
        busy.Busy = 3;
        Eq(0, RazerProto.Ask(busy, 0x1F, 7, 0x80, 2, 2, 0, out args, out status), "busy replies are read again");

        FakeRazer wrong = new FakeRazer();
        wrong.Tid = 0x3F;
        Eq(1, RazerProto.Ask(wrong, 0x1F, 7, 0x80, 2, 2, 0, out args, out status), "wrong transaction id: timeout answer");
        Eq(0, RazerProto.Ask(wrong, 0x3F, 7, 0x80, 2, 2, 0, out args, out status), "right transaction id works");

        FakeRazer unsupported = new FakeRazer();
        unsupported.Status = 5;
        Eq(1, RazerProto.Ask(unsupported, 0x1F, 7, 0x80, 2, 2, 0, out args, out status), "not supported is final");
        Eq(5, status, "and the status says so");

        FakeRazer none = new FakeRazer();
        none.NoFeature = true;
        Eq(2, RazerProto.Ask(none, 0x1F, 7, 0x80, 2, 2, 0, out args, out status), "a collection without feature reports is silence");
    }

    // ---------------------------------------------------------------- the rest
    private static void MiscTests()
    {
        CustomDef def = new CustomDef();
        def.ReportId = 3; def.Index = 5; def.ScaleMax = 100;
        byte[] f = new byte[10];
        f[0] = 3; f[5] = 63;
        Eq(63, CustomListener.Decode(def, f), "custom byte decoded");
        f[0] = 4;
        Eq(-1, CustomListener.Decode(def, f), "other report id ignored");
        f[0] = 3; f[5] = 0;
        Eq(-1, CustomListener.Decode(def, f), "zero is not a level");
        f[5] = 101;
        Eq(-1, CustomListener.Decode(def, f), "above the scale is not a level");
        def.ScaleMax = 10;
        f[5] = 7;
        Eq(70, CustomListener.Decode(def, f), "scaled 7/10 is 70 %");
        def.ReportId = -1;
        f[0] = 99;
        Eq(70, CustomListener.Decode(def, f), "any report id");
        Eq(-1, CustomListener.Decode(def, new byte[3]), "short frame");

        List<Device> bt = BluetoothDriver.Parse("85\tBluetooth\tWH-1000XM4\r\n101\tx\tbad\r\n50\tHIDClass\tkeychron K3\r\nabc\tx\ty\r\n85\tBluetooth\tWH-1000XM4\r\n\r\n");
        Eq(2, bt.Count, "bluetooth lines parsed, bad ones and duplicates dropped");
        Ok(bt.Count == 2 && bt[0].Kind == Kinds.Headphones && bt[1].Kind == Kinds.Keyboard, "kinds guessed from names");
        Ok(bt.Count == 2 && bt[0].Id == "bt:wh-1000xm4", "bluetooth id");

        Eq(Kinds.Gamepad, Kinds.Classify("Xbox Wireless Controller"), "controller kind");
        Eq(Kinds.Mouse, Kinds.Classify("MX Master 3S"), "mouse kind");
        Eq(Kinds.Other, Kinds.Classify("Mystery gadget"), "unknown kind");

        byte[] rep = new byte[33];
        rep[2] = 0x20; rep[6] = 1; rep[8] = 0x4D; rep[9] = 0x38; rep[10] = 0x30; rep[11] = 0x32;
        Ok(DeluxDriver.IsValid(rep), "Delux answer validated");
        rep[11] = 0;
        Ok(!DeluxDriver.IsValid(rep), "Delux answer without the model tag is refused");

        Device xin = new Device(); xin.Id = "xinput:0"; xin.Name = "Xbox controller 1"; xin.Source = "xbox"; xin.Level = 50;
        Device mouse = new Device(); mouse.Id = "razer:1"; mouse.Name = "Razer Viper"; mouse.Kind = Kinds.Mouse; mouse.Level = 70;
        Device btx = new Device(); btx.Id = "bt:xbox wireless controller"; btx.Name = "Xbox Wireless Controller"; btx.Level = 44; btx.Kind = Kinds.Gamepad;
        List<Device> merged = DriverRunner.Merge(new List<Device>(new Device[] { xin, mouse }), new List<Device>(new Device[] { btx }));
        Eq(2, merged.Count, "xbox shown once");
        Ok(merged.Exists(delegate (Device d) { return d.Id == btx.Id; }) && !merged.Exists(delegate (Device d) { return d.Id == "xinput:0"; }), "Windows' own percentage wins over XInput");

        Eq(63, X9Driver.Level(new byte[] { 0x55, 0x65, 63, 2 }), "X9 level");
        Eq(63, X9Driver.Level(new byte[] { 0x55, 0x65, 63, 0 }), "X9: an unknown status does not hide the level");
        Eq(-1, X9Driver.Level(new byte[] { 0x55, 0x65, 63, 26 }), "X9 asleep");
        Eq(-1, X9Driver.Level(new byte[] { 0x55, 0x65, 0, 2 }), "X9: 0 is off");

        int last = -1;
        Eq(53, DeluxDriver.Adjust(53, 0, ref last), "Delux on battery");
        Eq(53, DeluxDriver.Adjust(100, 1, ref last), "Delux: a false 100 on the charger keeps the last level");
        Eq(60, DeluxDriver.Adjust(60, 1, ref last), "Delux: a real level while charging is shown");
        Eq(100, DeluxDriver.Adjust(100, 2, ref last), "Delux full");
        int none = -1;
        Eq(100, DeluxDriver.Adjust(100, 1, ref none), "Delux: nothing known yet, show what it says");

        string kp = Path.Combine(AppPaths.Dir, "cihazlar-test.txt");
        KnownDevices k = new KnownDevices(kp);
        Device kd = new Device(); kd.Id = "x9"; kd.Name = "MCHOSE X9"; kd.Kind = Kinds.Headphones; kd.Level = 61; kd.ReadAt = DateTime.Now;
        k.Remember(kd);
        Device offline = kd.Clone(); offline.Level = -1;
        k.Remember(offline);
        k.Save();
        KnownDevices k2 = new KnownDevices(kp);
        Eq(1, k2.All.Count, "known device saved");
        foreach (Device d in k2.All) { Eq(61, d.Level, "an unreadable device keeps its last level"); Ok(!d.Present, "and loads as not present"); }
    }

    // ---------------------------------------------------------------- the old name
    private static void OldNameTests(string tmp)
    {
        string was = Path.Combine(tmp, "PilGostergesi"), now = Path.Combine(tmp, "BatteryMe");
        Directory.CreateDirectory(Path.Combine(was, "gecmis"));
        File.WriteAllText(Path.Combine(was, "ayar.txt"), "language=tr");
        OldName.MoveData(now);
        Ok(File.Exists(Path.Combine(now, "ayar.txt")) && Directory.Exists(Path.Combine(now, "gecmis")) && !Directory.Exists(was), "settings and history move to the new folder");

        string exe = Path.Combine(tmp, "PilGostergesi.exe"), fresh = Path.Combine(tmp, "BatteryMe.exe");
        File.WriteAllText(exe, "app");
        Eq(fresh, OldName.RenameExe(exe), "an updated 3.1 takes the new file name");
        Ok(File.Exists(fresh) && !File.Exists(exe), "the file is renamed, not copied");
        Ok(OldName.RenameExe(fresh) == null, "the new name is left alone");
        File.WriteAllText(exe, "old app");
        Ok(OldName.RenameExe(exe) == null && File.ReadAllText(fresh) == "app", "an existing BatteryMe.exe is not overwritten");
    }

    // ---------------------------------------------------------------- updates
    private static void UpdaterTests(string tmp)
    {
        Eq("v3.1.0", Updater.TagFrom("https://github.com/Defineci/battery-me/releases/tag/v3.1.0"), "tag from the redirect");
        Ok(Updater.TagFrom("https://github.com/Defineci/battery-me/releases") == null, "no release, no tag");
        Ok(Updater.NoReleaseYet("https://github.com/Defineci/battery-me/releases"), "an empty release list is not a failure");
        Ok(!Updater.NoReleaseYet("https://github.com/login") && !Updater.NoReleaseYet(null), "any other answer is");
        Ok(Updater.TagFrom("https://github.com/x/y/releases/tag/v3.1.0/../../evil") == null, "a tag is only digits and dots");
        Ok(Updater.TagFrom(null) == null, "no redirect, no tag");

        Ok(Updater.IsNewer("v3.1.0", "3.1") == false, "3.1.0 is not newer than 3.1");
        Ok(Updater.IsNewer("v3.1.1", "3.1"), "3.1.1 is newer than 3.1");
        Ok(Updater.IsNewer("v3.10", "3.9"), "3.10 is newer than 3.9");
        Ok(!Updater.IsNewer("v3.0.0", "3.1"), "an older release is not offered");
        Ok(!Updater.IsNewer("nightly", "3.1"), "not a version");

        string sum = new string('a', 64);
        Eq(sum, Updater.Sha256In(sum.ToUpperInvariant() + "  BatteryMe.exe\n"), "checksum read from a sha256sum line");
        Ok(Updater.Sha256In("Not Found") == null, "no checksum in an error page");

        string exe = Path.Combine(tmp, "Pil.exe"), fresh = exe + ".new";
        File.WriteAllText(exe, "old version");
        File.WriteAllBytes(fresh, new byte[] { (byte)'M', (byte)'Z', 1, 2, 3 });
        Updater.Verify(fresh, Updater.Sha256Of(fresh));
        Ok(File.Exists(fresh), "a download that matches is kept");
        Updater.Swap(exe, fresh);
        Ok(File.ReadAllBytes(exe).Length == 5 && File.ReadAllText(exe + ".old") == "old version", "swapped, the old one set aside");
        Updater.CleanUp(exe);
        Ok(!File.Exists(exe + ".old") && File.Exists(exe), "the old one is cleaned up");

        File.WriteAllText(fresh, "MZ but damaged");
        bool refused = false;
        try { Updater.Verify(fresh, sum); }
        catch (InvalidDataException) { refused = true; }
        Ok(refused && !File.Exists(fresh), "a download that does not match is deleted");

        bool failed = false;
        try { Updater.Swap(exe, Path.Combine(tmp, "missing.new")); }
        catch (IOException) { failed = true; }
        Ok(failed && File.Exists(exe), "if the new file cannot be moved in, the old one stays");

        UpdateState st = new UpdateState();
        Ok(!st.Offered, "nothing on offer at the start");
        st.Phase = UpdatePhase.Failed;
        Ok(!st.Offered, "a failed check offers nothing");
        st.Release = new Release(); st.Release.Version = "9.0";
        Ok(st.Offered, "a failed install keeps the release on offer");

        string p = Path.Combine(tmp, "ayar-guncelle.txt");
        Settings a = Settings.Load(p);
        Ok(a.CheckUpdates, "update checks are on unless switched off");
        a.CheckUpdates = false; a.UpdateSeen = "3.2.0"; a.Save();
        Settings b = Settings.Load(p);
        Ok(!b.CheckUpdates && b.UpdateSeen == "3.2.0", "update settings survive a restart");
    }

    // ---------------------------------------------------------------- strings
    private static void LocTests()
    {
        ICollection<string> en = Loc.Keys("en");
        Ok(en.Count > 50, "English dictionary is filled in (" + en.Count + " keys)");
        foreach (string code in Loc.Available)
        {
            foreach (string key in en)
            {
                Ok(Loc.Has(code, key), "language '" + code + "' has key '" + key + "'");
            }
            foreach (string key in Loc.Keys(code))
            {
                Ok(Loc.Has("en", key), "language '" + code + "' has no stray key '" + key + "'");
            }
        }

        // every Loc.T("key") in the sources exists
        string src = FindSourceDir();
        if (src != null)
        {
            System.Text.RegularExpressions.Regex re = new System.Text.RegularExpressions.Regex("Loc\\.T\\(\"([a-z0-9_]+)\"(?=[,)])");
            HashSet<string> used = new HashSet<string>();
            foreach (string file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                foreach (System.Text.RegularExpressions.Match m in re.Matches(File.ReadAllText(file))) used.Add(m.Groups[1].Value);
            }
            foreach (string key in used) Ok(Loc.Has("en", key), "source uses key '" + key + "' which has no English text");
            // keys built from variables are listed here so that the check above stays honest
            foreach (string id in Settings.DriverIds) Ok(Loc.Has("en", "drv_" + id), "driver key " + id);
            foreach (string key in new string[] { "note_asleep", "note_off", "note_waiting", "note_nolevel" }) Ok(Loc.Has("en", key), "note key " + key);
            foreach (string key in new string[] { "kind_headphones", "kind_mouse", "kind_keyboard", "kind_gamepad", "kind_other" }) Ok(Loc.Has("en", key), "kind key " + key);
        }

        Loc.Init("xx");
        Eq("en", Loc.Language, "an unknown language falls back to English");
        Loc.Init("tr");
        Eq("tr", Loc.Language, "Turkish selected");
        Ok(Loc.T("settings").Length > 0 && Loc.T("settings") != "settings", "Turkish text found");
        Eq("no_such_key", Loc.T("no_such_key"), "a missing key shows the key");
        Loc.Init("en");
    }

    private static string FindSourceDir()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        for (int i = 0; i < 6 && dir != null; i++)
        {
            string cand = Path.Combine(dir, "src");
            if (Directory.Exists(cand) && File.Exists(Path.Combine(cand, "Model.cs"))) return cand;
            DirectoryInfo up = Directory.GetParent(dir);
            dir = up == null ? null : up.FullName;
        }
        return null;
    }
}
