// Battery Me - up to 3.1 the app was called "Pil Göstergesi". This carries over what that version
// left on the computer.
using System;
using System.IO;
using Microsoft.Win32;

namespace BatteryMe
{
    internal static class OldName
    {
        public const string Id = "PilGostergesi";      // the data folder and start-with-Windows entry
        public const string Exe = Id + ".exe";

        // settings, history and known devices move to the new folder, once
        public static void MoveData(string dir)
        {
            try
            {
                string old = Path.Combine(Path.GetDirectoryName(dir), Id);
                if (Directory.Exists(old) && !Directory.Exists(dir)) Directory.Move(old, dir);
            }
            catch { }   // the app then starts fresh and the old folder stays as it was
        }

        // A 3.1 that updated itself still has the old file name. A running .exe may be renamed:
        // returns the new path, or null when there is nothing to do.
        public static string RenameExe(string exe)
        {
            try
            {
                if (!string.Equals(Path.GetFileName(exe), Exe, StringComparison.OrdinalIgnoreCase)) return null;
                string to = Path.Combine(Path.GetDirectoryName(exe), Updater.ExeName);
                if (File.Exists(to)) return null;
                File.Move(exe, to);
                return to;
            }
            catch { return null; }
        }

        // "Start with Windows" under the old name becomes an entry for this program
        public static void TakeOverStartup(string exe)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (k == null || k.GetValue(Id) == null) return;
                    k.DeleteValue(Id, false);
                    Startup.Set(true, exe);
                }
            }
            catch { }
        }

        // what an update made by the old version left behind
        public static void CleanUp(string exe)
        {
            Updater.CleanUp(Path.Combine(Path.GetDirectoryName(exe), Exe));
        }
    }
}
