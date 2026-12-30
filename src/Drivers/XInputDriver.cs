// Xbox controllers (and anything else that shows up as an XInput pad): XInputGetBatteryInformation.
// Windows reports four steps only (empty, low, medium, full), so the level is approximate. A controller
// on a cable reports "wired" and has no battery to show; those are skipped.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal static class XInputProto
    {
        public static bool Map(byte batteryType, byte batteryLevel, out int level)
        {
            level = -1;
            if (batteryType != 2 && batteryType != 3 && batteryType != 0xFF) return false;   // disconnected or wired
            switch (batteryLevel)
            {
                case 0: level = 5; return true;
                case 1: level = 20; return true;
                case 2: level = 50; return true;
                case 3: level = 100; return true;
            }
            return false;
        }
    }

    internal class XInputDriver : IDriver
    {
        private static bool use13;
        private static bool unavailable;

        public string Id { get { return "xbox"; } }

        private static uint Query(uint slot, out Native.XINPUT_BATTERY_INFORMATION info)
        {
            if (!use13)
            {
                try { return Native.XInputGetBatteryInformation14(slot, 0, out info); }
                catch (DllNotFoundException) { use13 = true; }
                catch (EntryPointNotFoundException) { use13 = true; }
            }
            try { return Native.XInputGetBatteryInformation13(slot, 0, out info); }
            catch (DllNotFoundException) { unavailable = true; }
            catch (EntryPointNotFoundException) { unavailable = true; }
            info = new Native.XINPUT_BATTERY_INFORMATION();
            return 1167;
        }

        public List<Device> Read(DriverContext ctx)
        {
            List<Device> list = new List<Device>();
            if (unavailable) return list;
            for (uint slot = 0; slot < 4; slot++)
            {
                Native.XINPUT_BATTERY_INFORMATION info;
                uint rc = Query(slot, out info);
                if (unavailable) break;
                if (rc != 0) continue;   // 1167: no controller in this slot
                int level;
                if (!XInputProto.Map(info.BatteryType, info.BatteryLevel, out level)) continue;
                Device d = new Device();
                d.Id = "xinput:" + slot;
                d.Name = "Xbox controller " + (slot + 1);
                d.Kind = Kinds.Gamepad;
                d.Level = level;
                d.Approx = true;
                d.Raw = "type " + info.BatteryType + " level " + info.BatteryLevel;
                list.Add(d);
            }
            return list;
        }
    }
}
