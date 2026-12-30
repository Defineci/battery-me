// Pil Göstergesi - smooths the readings of one device so a stray value does not reach the display.
//  - A failed read keeps the last good value for 10 minutes ("last value").
//  - A reading clearly higher than the last one (more than +1) is held back unless the device is
//    charging, until it has come out the same three times in a row: a battery does not climb
//    from 90 to 100 by itself.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal class Track
    {
        public int Last = -1;
        public DateTime LastAt = DateTime.MinValue;
        public int Pending = -1;
        public int PendingCount = 0;
    }

    internal class Smoother
    {
        public static int KeepMinutes = 10;

        private readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>(StringComparer.OrdinalIgnoreCase);

        private Track Get(string id)
        {
            Track t;
            if (!tracks.TryGetValue(id, out t))
            {
                t = new Track();
                tracks[id] = t;
            }
            return t;
        }

        // reading < 0: the read failed. Returns the level to show (-1 = none).
        public int Apply(string id, string who, int reading, bool charging, string raw, DateTime now, out bool stale)
        {
            Track t = Get(id);
            stale = false;
            if (reading < 0)
            {
                if (t.Last >= 0 && (now - t.LastAt).TotalMinutes < KeepMinutes)
                {
                    stale = true;
                    Journal.Write(who, "no reading -> keeping last value " + t.Last + "   [" + raw + "]");
                    return t.Last;
                }
                Journal.Write(who, "no reading   [" + raw + "]");
                return -1;
            }

            int result;
            string verdict;
            if (t.Last < 0 || reading <= t.Last + 1 || charging)
            {
                result = reading;
                verdict = "accepted";
                t.Pending = -1;
                t.PendingCount = 0;
            }
            else
            {
                if (t.Pending == reading) t.PendingCount++;
                else
                {
                    t.Pending = reading;
                    t.PendingCount = 1;
                }
                if (t.PendingCount >= 3)
                {
                    result = reading;
                    verdict = "accepted (same 3 times)";
                    t.Pending = -1;
                    t.PendingCount = 0;
                }
                else
                {
                    result = t.Last;
                    verdict = "HELD rise " + t.Last + "->" + reading + " (" + t.PendingCount + "/3)";
                }
            }
            t.Last = result;
            t.LastAt = now;
            Journal.Write(who, "reading=" + reading + " shown=" + result + "  " + verdict + "   [" + raw + "]");
            return result;
        }
    }
}
