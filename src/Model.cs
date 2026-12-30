// Pil Göstergesi - device model shared by every driver and the UI.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal static class Kinds
    {
        public const string Headphones = "headphones";
        public const string Mouse = "mouse";
        public const string Keyboard = "keyboard";
        public const string Gamepad = "gamepad";
        public const string Other = "other";

        public static int Order(string kind)
        {
            switch (kind)
            {
                case Headphones: return 0;
                case Mouse: return 1;
                case Keyboard: return 2;
                case Gamepad: return 3;
                default: return 4;
            }
        }

        public static string LabelKey(string kind)
        {
            switch (kind)
            {
                case Headphones: return "kind_headphones";
                case Mouse: return "kind_mouse";
                case Keyboard: return "kind_keyboard";
                case Gamepad: return "kind_gamepad";
                default: return "kind_other";
            }
        }

        public static string Classify(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (Has(n, "mouse", "fare", "mx master", "mx anywhere", "pebble", "m720", "m590", "m585",
                       "g502", "g305", "g pro", "deathadder", "viper", "basilisk", "trackball", "delux", "m800"))
                return Mouse;
            if (Has(n, "keyboard", "klavye", "keys", "k380", "k780", "k400", "keychron",
                       "blackwidow", "huntsman", "mx mechanical", "freewolf", "k8"))
                return Keyboard;
            if (Has(n, "controller", "gamepad", "dualsense", "dualshock", "xbox", "joy-con", "pro controller", "kol"))
                return Gamepad;
            if (Has(n, "headphone", "headset", "buds", "airpods", "kulakl", "earbud", "earphone",
                       "wh-", "wf-", "jabra", "bose", "freebuds", "soundcore", "arctis", "liberty", "mchose x9"))
                return Headphones;
            return Other;
        }

        private static bool Has(string text, params string[] words)
        {
            foreach (string w in words)
            {
                if (text.IndexOf(w, StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }
    }

    internal class Device
    {
        public string Id = "";            // stable key for history and settings
        public string Name = "";
        public string Kind = Kinds.Other;
        public int Level = -1;            // 0-100; -1 = no value (asleep / unreadable)
        public bool Charging;
        public bool Full;                 // reported "fully charged" (cable still connected)
        public bool Smooth;               // the reading goes through the Smoother (HID drivers); false for Windows' own value
        public string Raw = "";           // raw bytes, written to the reading log
        public bool Approx;               // coarse level (for example Xbox reports 4 steps)
        public bool Stale;                // last good value kept after a failed read
        public bool Present = true;       // false: a known device that is not seen right now
        public string Source = "";        // driver id, shown in the detail page
        public string NoteKey = "";       // localisation key that explains Level < 0
        public DateTime ReadAt = DateTime.MinValue;

        public bool HasLevel { get { return Level >= 0; } }

        public string Label
        {
            get
            {
                switch (Kind)
                {
                    case Kinds.Headphones: return Loc.T("kind_headphones");
                    case Kinds.Mouse: return Loc.T("kind_mouse");
                    case Kinds.Keyboard: return Loc.T("kind_keyboard");
                    case Kinds.Gamepad: return Loc.T("kind_gamepad");
                    default: return Name.Length > 14 ? Name.Substring(0, 14) : Name;
                }
            }
        }

        public Device Clone()
        {
            return (Device)MemberwiseClone();
        }

        public static int Compare(Device a, Device b)
        {
            int c = Kinds.Order(a.Kind).CompareTo(Kinds.Order(b.Kind));
            if (c != 0) return c;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }
    }

    // One reading of one device in the history files.
    internal struct Sample
    {
        public long T;        // unix seconds (UTC)
        public int Level;
        public bool Charging;

        public Sample(long t, int level, bool charging)
        {
            T = t;
            Level = level;
            Charging = charging;
        }

        public DateTime Time { get { return Clock.FromUnix(T); } }
    }

    internal static class Clock
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static long ToUnix(DateTime utc)
        {
            return (long)(utc - Epoch).TotalSeconds;
        }

        public static long NowUnix()
        {
            return ToUnix(DateTime.UtcNow);
        }

        public static DateTime FromUnix(long t)
        {
            return Epoch.AddSeconds(t).ToLocalTime();
        }
    }
}
