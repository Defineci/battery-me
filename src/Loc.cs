// Pil Göstergesi - localisation. The language follows Windows; any language that has no
// dictionary falls back to English. Add a language by adding a dictionary in LocStrings.cs
// and its code to Loc.Available.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PilGostergesi
{
    internal static partial class Loc
    {
        // codes with a complete dictionary
        public static readonly string[] Available = new string[] { "en", "tr" };

        private static Dictionary<string, string> en;
        private static Dictionary<string, string> current;
        private static string lang = "en";

        public static string Language { get { return lang; } }

        // setting: "auto" or a language code
        public static void Init(string setting)
        {
            en = Strings("en");
            string code = (setting ?? "auto").Trim().ToLowerInvariant();
            if (code.Length == 0 || code == "auto")
            {
                try { code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant(); }
                catch { code = "en"; }
            }
            if (Array.IndexOf(Available, code) < 0) code = "en";
            lang = code;
            current = Strings(code);
        }

        public static string T(string key)
        {
            if (current == null) Init("auto");
            string v;
            if (current.TryGetValue(key, out v)) return v;
            if (en.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string T(string key, params object[] args)
        {
            try { return string.Format(CultureInfo.CurrentCulture, T(key), args); }
            catch (FormatException) { return T(key); }
        }

        public static bool Has(string code, string key)
        {
            return Strings(code).ContainsKey(key);
        }

        public static ICollection<string> Keys(string code)
        {
            return Strings(code).Keys;
        }

        // "40 s ago", "3 min ago", "2 h ago"
        public static string Ago(DateTime t)
        {
            if (t == DateTime.MinValue) return T("never");
            double s = (DateTime.Now - t).TotalSeconds;
            if (s < 5) return T("just_now");
            if (s < 90) return T("ago_s", (int)Math.Round(s));
            if (s < 5400) return T("ago_m", (int)Math.Round(s / 60));
            if (s < 172800) return T("ago_h", (int)Math.Round(s / 3600));
            return T("ago_d", (int)Math.Round(s / 86400));
        }

        // 1d 4h, 7h, 25m (rounded before it is split, so 47.8 h is 2d, never 1d 24h)
        // number and date formats that match the language the app is shown in
        public static CultureInfo Culture
        {
            get { return Language == "tr" ? new CultureInfo("tr-TR") : CultureInfo.InvariantCulture; }
        }

        public static string Duration(double hours)
        {
            int whole = (int)Math.Round(hours);
            if (whole >= 24)
            {
                int h = whole % 24;
                string d = T("dur_d", whole / 24);
                return h > 0 ? d + " " + T("dur_h", h) : d;
            }
            int minutes = (int)Math.Max(5, Math.Round(hours * 60));
            return minutes < 60 ? T("dur_m", minutes) : T("dur_h", whole);
        }
    }
}
