// Pil Göstergesi - finds the byte that looks like a battery level in the input reports recorded by
// the set-up wizard. Pure function.
using System;
using System.Collections.Generic;

namespace PilGostergesi
{
    internal class CalFrame
    {
        public int Col;          // index of the collection it came from
        public byte[] Data;      // Data[0] is the report id

        public CalFrame(int col, byte[] data)
        {
            Col = col;
            Data = data;
        }
    }

    internal class Candidate
    {
        public int Col;
        public int ReportId;
        public int Index;
        public int Raw;
        public int ScaleMax = 100;
        public int Score;
        public int Frames;

        public int Level { get { return (int)Math.Round(Raw * 100.0 / ScaleMax); } }
    }

    internal static class Calibration
    {
        public const int MaxCandidates = 12;

        // knownLevel: what the vendor software shows right now (1-100), or 0 if unknown.
        public static List<Candidate> Find(List<CalFrame> frames, int knownLevel)
        {
            Dictionary<string, List<CalFrame>> groups = new Dictionary<string, List<CalFrame>>();
            foreach (CalFrame f in frames)
            {
                if (f.Data == null || f.Data.Length < 2) continue;
                string key = f.Col + ":" + f.Data[0];
                List<CalFrame> l;
                if (!groups.TryGetValue(key, out l))
                {
                    l = new List<CalFrame>();
                    groups[key] = l;
                }
                l.Add(f);
            }

            List<Candidate> result = new List<Candidate>();
            foreach (List<CalFrame> g in groups.Values)
            {
                int len = g[0].Data.Length;
                for (int i = 1; i < len; i++)
                {
                    int last = -1, min = 256, max = -1, seen = 0;
                    bool outOfRange = false;
                    foreach (CalFrame f in g)
                    {
                        if (i >= f.Data.Length) continue;
                        int v = f.Data[i];
                        if (v == 0) continue;                 // "no value yet"
                        if (v > 100) { outOfRange = true; break; }
                        last = v;
                        min = Math.Min(min, v);
                        max = Math.Max(max, v);
                        seen++;
                    }
                    // a battery does not move by more than a few percent within half a minute
                    if (outOfRange || last < 0 || max - min > 5) continue;

                    Candidate c = new Candidate();
                    c.Col = g[0].Col;
                    c.ReportId = g[0].Data[0];
                    c.Index = i;
                    c.Raw = last;
                    c.Frames = seen;

                    if (knownLevel > 0)
                    {
                        int diff = Math.Abs(last - knownLevel);
                        if (diff <= 3) c.Score = 100 - diff * 10;
                        else if (last <= 10 && Math.Abs(last * 10 - knownLevel) <= 5)
                        {
                            c.ScaleMax = 10;
                            c.Score = 40;
                        }
                        else continue;
                    }
                    else
                    {
                        if (last < 5) continue;
                        c.Score = 10;
                        if (min == max && seen >= 2) c.Score += 5;
                        if (last % 5 != 0) c.Score += 2;      // round numbers are often settings, not levels
                    }
                    result.Add(c);
                }
            }

            result.Sort(delegate (Candidate a, Candidate b)
            {
                int x = b.Score.CompareTo(a.Score);
                if (x != 0) return x;
                x = b.Frames.CompareTo(a.Frames);
                if (x != 0) return x;
                x = a.Col.CompareTo(b.Col);
                return x != 0 ? x : a.Index.CompareTo(b.Index);
            });
            if (result.Count > MaxCandidates) result.RemoveRange(MaxCandidates, result.Count - MaxCandidates);
            return result;
        }
    }
}
