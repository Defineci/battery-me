// Pil Göstergesi - driver plumbing. A driver looks at the HID collections (and anything else it
// needs) and returns the devices it found. A driver never throws: one failing family must not
// take the others down.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal class DriverContext
    {
        public Settings Settings;
        public List<HidCol> Cols;
    }

    internal interface IDriver
    {
        string Id { get; }
        List<Device> Read(DriverContext ctx);
    }

    internal static class DriverRunner
    {
        private static readonly IDriver[] fast = new IDriver[]
        {
            new X9Driver(), new DeluxDriver(), new PlayStationDriver(), new LogitechDriver(),
            new RazerDriver(), new XInputDriver(), new CustomDriver()
        };

        // The quick drivers (HID, XInput). A few hundred milliseconds in total.
        public static List<Device> ReadHid(Settings settings)
        {
            DriverContext ctx = new DriverContext();
            ctx.Settings = settings;
            ctx.Cols = HidEnum.Enumerate();
            List<Device> all = new List<Device>();
            foreach (IDriver d in fast)
            {
                if (d.Id != "custom" && !settings.DriverEnabled(d.Id)) continue;
                try
                {
                    List<Device> found = d.Read(ctx);
                    if (found != null)
                    {
                        foreach (Device x in found)
                        {
                            if (x.Source.Length == 0) x.Source = d.Id;
                            if (x.ReadAt == DateTime.MinValue) x.ReadAt = DateTime.Now;
                            all.Add(x);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Journal.Write("DRV  ", d.Id + " failed: " + ex.GetType().Name + " " + ex.Message);
                }
            }
            return all;
        }

        // Bluetooth devices that report a battery to Windows (a PowerShell query that takes seconds).
        public static List<Device> ReadBluetooth(Settings settings)
        {
            if (!settings.DriverEnabled("bluetooth")) return new List<Device>();
            try
            {
                List<Device> found = new BluetoothDriver().Read(null);
                foreach (Device x in found) x.ReadAt = DateTime.Now;
                return found;
            }
            catch (Exception ex)
            {
                Journal.Write("DRV  ", "bluetooth failed: " + ex.Message);
                return new List<Device>();
            }
        }

        // Merges the lists. Same id: the first one wins. An Xbox pad that Windows also lists over
        // Bluetooth is shown once, with Windows' own percentage instead of XInput's four steps.
        public static List<Device> Merge(List<Device> hid, List<Device> bt)
        {
            List<Device> all = new List<Device>();
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool btXbox = false;
            foreach (Device b in bt)
            {
                if (b.Name.IndexOf("xbox", StringComparison.OrdinalIgnoreCase) >= 0) btXbox = true;
            }
            foreach (Device d in hid)
            {
                if (btXbox && d.Source == "xbox") continue;
                if (!ids.Add(d.Id)) continue;
                names.Add(d.Name);
                all.Add(d);
            }
            foreach (Device b in bt)
            {
                if (ids.Contains(b.Id) || names.Contains(b.Name)) continue;
                ids.Add(b.Id);
                all.Add(b);
            }
            all.Sort(Device.Compare);
            return all;
        }
    }
}
