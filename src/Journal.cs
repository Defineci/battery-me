// Pil Göstergesi - reading log for troubleshooting: %APPDATA%\PilGostergesi\okuma-kaydi.txt
using System;
using System.IO;
using System.Text;

namespace PilGostergesi
{
    internal static class AppPaths
    {
        // overridden by the tests
        public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PilGostergesi");

        public static string File(string name)
        {
            return Path.Combine(Dir, name);
        }
    }

    internal static class Journal
    {
        private static readonly object gate = new object();

        public static void Write(string who, string text)
        {
            try
            {
                lock (gate)
                {
                    string path = AppPaths.File("okuma-kaydi.txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (System.IO.File.Exists(path) && new FileInfo(path).Length > 300000)
                    {
                        string[] all = System.IO.File.ReadAllLines(path, Encoding.UTF8);
                        int from = all.Length / 2;
                        string[] keep = new string[all.Length - from];
                        Array.Copy(all, from, keep, 0, keep.Length);
                        System.IO.File.WriteAllLines(path, keep, Encoding.UTF8);
                    }
                    System.IO.File.AppendAllText(path, DateTime.Now.ToString("MM-dd HH:mm:ss") + "  " + who + "  " + text + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static string Tail(int n)
        {
            try
            {
                lock (gate)
                {
                    string path = AppPaths.File("okuma-kaydi.txt");
                    if (!System.IO.File.Exists(path)) return Loc.T("no_log");
                    string[] lines = System.IO.File.ReadAllLines(path, Encoding.UTF8);
                    int from = Math.Max(0, lines.Length - n);
                    StringBuilder sb = new StringBuilder();
                    for (int i = from; i < lines.Length; i++) sb.AppendLine(lines[i]);
                    return sb.ToString();
                }
            }
            catch { return Loc.T("log_unreadable"); }
        }
    }
}
