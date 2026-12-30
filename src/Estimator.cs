// Pil Göstergesi - drain rate and time-left maths. Pure functions, no UI and no I/O.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal static class Estimator
    {
        // A small rise without a charge is a reading wobbling between two steps (a DualSense reports in
        // 10 % steps and can flip 55, 45, 55, 45), so it cancels the drop before it. A bigger rise is a
        // charge the device did not flag.
        public const int Wobble = 15;

        // less than this is not enough to say anything about a rate
        public const int MinDrop = 3;
        public const int MinSeconds = 3600;

        // Average drain in % per hour: total % lost over the time the device was actually watched and not
        // charging. Flat stretches count (the history has a line at least every 20 minutes), but two
        // kinds of time do not, because they say nothing about how fast the battery empties:
        //  - gaps: the app, the computer or the device was off;
        //  - time at 100 %: many devices stay on "100" for hours after a charge.
        public static double? DrainPerHour(List<Sample> history)
        {
            if (history == null || history.Count < 2) return null;
            double totalDrop = 0, totalSeconds = 0;
            for (int i = 1; i < history.Count; i++)
            {
                Sample a = history[i - 1];
                Sample b = history[i];
                if (a.Charging || b.Charging || a.Level >= 100) continue;
                long seconds = b.T - a.T;
                if (seconds <= 0 || seconds > History.GapSeconds) continue;
                int drop = a.Level - b.Level;
                if (drop < -Wobble) continue;       // an unflagged charge
                totalDrop += drop;
                totalSeconds += seconds;
            }
            if (totalDrop < MinDrop || totalSeconds < MinSeconds) return null;
            return totalDrop / (totalSeconds / 3600.0);
        }

        public static double? HoursLeft(List<Sample> history, int level)
        {
            // at 100 % there is nothing to estimate yet: it can be anything from "just full" to "90 %"
            if (level < 0 || level >= 100) return null;
            double? rate = DrainPerHour(history);
            if (!rate.HasValue || rate.Value <= 0) return null;
            return level / rate.Value;
        }

        // When the device was last on charge: the newest charging sample, or the newest rise bigger than a wobble.
        public static DateTime? LastCharged(List<Sample> history)
        {
            if (history == null) return null;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (history[i].Charging) return history[i].Time;
                if (i > 0 && history[i].Level - history[i - 1].Level > Wobble) return history[i].Time;
            }
            return null;
        }
    }

    internal static class LowBattery
    {
        // Decides whether to show a low-battery alert now. `alerted` remembers that the alert for the
        // current discharge was already shown; it re-arms when the level climbs 5 points above the
        // threshold or the device goes on charge.
        public static bool Check(ref bool alerted, int level, bool charging, int threshold)
        {
            if (level < 0) return false;
            if (charging || level >= threshold + 5)
            {
                alerted = false;
                return false;
            }
            if (level <= threshold && !alerted)
            {
                alerted = true;
                return true;
            }
            return false;
        }
    }
}
