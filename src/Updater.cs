// Pil Göstergesi - new versions. The app asks GitHub which release is the newest and can put that
// version in its own place: there is no installer, the one .exe file is swapped for the new one.
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PilGostergesi
{
    internal enum UpdatePhase { Idle, Checking, UpToDate, Available, Downloading, Failed }

    internal class Release
    {
        public string Tag;       // "v3.1.0"
        public string Version;   // "3.1.0"
        public string Sha256;    // of PilGostergesi.exe, lower case
    }

    // What the windows show about updates.
    internal class UpdateState
    {
        public UpdatePhase Phase = UpdatePhase.Idle;
        public Release Release;  // the newer release, once one was found

        public string Version { get { return Release == null ? "" : Release.Version; } }

        // a newer version waits to be installed, is being installed, or could not be installed
        public bool Offered
        {
            get { return Release != null && (Phase == UpdatePhase.Available || Phase == UpdatePhase.Downloading || Phase == UpdatePhase.Failed); }
        }
    }

    internal static class Updater
    {
        public const string ProjectUrl = "https://github.com/Defineci/battery-me";
        public const string DownloadPage = ProjectUrl + "/releases/latest";
        private const string ExeName = "PilGostergesi.exe";
        private const int MaxBytes = 20 * 1024 * 1024;

        // "https://github.com/.../releases/tag/v3.1.0" -> "v3.1.0"
        public static string TagFrom(string location)
        {
            if (location == null) return null;
            Match m = Regex.Match(location, "/releases/tag/(v?[0-9]{1,5}(\\.[0-9]{1,5}){1,3})$");
            return m.Success ? m.Groups[1].Value : null;
        }

        // GitHub sends "latest" to the plain list when nothing has been released
        public static bool NoReleaseYet(string location)
        {
            return location != null && location.EndsWith("/releases", StringComparison.Ordinal);
        }

        // "v3.1.0" or "3.1" -> 3.1.0.0; null if it is not a version
        public static Version Parse(string text)
        {
            if (text == null) return null;
            Match m = Regex.Match(text.Trim(), "^v?([0-9]{1,5})\\.([0-9]{1,5})(?:\\.([0-9]{1,5}))?(?:\\.([0-9]{1,5}))?$");
            if (!m.Success) return null;
            int[] n = new int[4];
            for (int i = 0; i < 4; i++)
            {
                if (m.Groups[i + 1].Success) n[i] = int.Parse(m.Groups[i + 1].Value, CultureInfo.InvariantCulture);
            }
            return new Version(n[0], n[1], n[2], n[3]);
        }

        public static bool IsNewer(string candidate, string current)
        {
            Version a = Parse(candidate), b = Parse(current);
            return a != null && b != null && a > b;
        }

        // the checksum at the start of a "sha256sum" line
        public static string Sha256In(string text)
        {
            if (text == null) return null;
            Match m = Regex.Match(text.Trim(), "^([0-9a-fA-F]{64})(\\s|$)");
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        public static string Sha256Of(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                StringBuilder sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(stream)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string Asset(string tag, string name)
        {
            return ProjectUrl + "/releases/download/" + tag + "/" + name;
        }

        private static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2; GitHub refuses older
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "PilGostergesi/" + TrayApp.Version;
            r.Timeout = 20000;
            r.ReadWriteTimeout = 30000;
            return r;
        }

        // The newer release, or null when this is the newest. Throws when GitHub cannot be reached.
        public static Release Check(string current)
        {
            HttpWebRequest latest = Request(DownloadPage);
            latest.AllowAutoRedirect = false;   // the address it points to names the newest tag
            string location;
            using (WebResponse answer = latest.GetResponse())
            {
                location = answer.Headers["Location"];
            }
            string tag = TagFrom(location);
            if (tag == null)
            {
                if (NoReleaseYet(location)) return null;
                throw new InvalidDataException("unexpected answer from GitHub");
            }
            if (!IsNewer(tag, current)) return null;

            // The checksum file is uploaded together with the .exe, a few minutes after a release is
            // made. Until it is there, the release is not ready to be offered.
            string sums;
            try
            {
                using (WebResponse answer = Request(Asset(tag, ExeName + ".sha256")).GetResponse())
                using (StreamReader reader = new StreamReader(answer.GetResponseStream(), Encoding.ASCII))
                {
                    char[] head = new char[256];
                    sums = new string(head, 0, reader.ReadBlock(head, 0, head.Length));
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse refused = ex.Response as HttpWebResponse;
                if (refused != null && refused.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }

            Release found = new Release();
            found.Tag = tag;
            found.Version = tag.TrimStart('v');
            found.Sha256 = Sha256In(sums);
            if (found.Sha256 == null) throw new InvalidDataException("unreadable checksum file");
            return found;
        }

        // Fetches the new .exe to `target` and keeps it only if it is exactly the released file.
        public static void Download(Release release, string target)
        {
            using (WebResponse answer = Request(Asset(release.Tag, ExeName)).GetResponse())
            using (Stream from = answer.GetResponseStream())
            using (FileStream to = new FileStream(target, FileMode.Create, FileAccess.Write))
            {
                byte[] buffer = new byte[16384];
                int total = 0, n;
                while ((n = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += n;
                    if (total > MaxBytes) throw new InvalidDataException("the download is far too large");
                    to.Write(buffer, 0, n);
                }
            }
            Verify(target, release.Sha256);
        }

        public static void Verify(string file, string sha256)
        {
            byte[] start = new byte[2];
            using (FileStream stream = File.OpenRead(file))
            {
                stream.Read(start, 0, 2);
            }
            if (start[0] == 'M' && start[1] == 'Z' && Sha256Of(file) == sha256) return;
            File.Delete(file);
            throw new InvalidDataException("the downloaded file does not match its checksum");
        }

        // A running .exe cannot be overwritten, but it can be renamed: move it aside and put the new
        // one under its name. If that fails, the old one goes back.
        public static void Swap(string exe, string fresh)
        {
            string aside = exe + ".old";
            if (File.Exists(aside)) File.Delete(aside);
            File.Move(exe, aside);
            try { File.Move(fresh, exe); }
            catch
            {
                File.Move(aside, exe);
                throw;
            }
        }

        // removes what the last update left behind
        public static void CleanUp(string exe)
        {
            foreach (string left in new string[] { exe + ".old", exe + ".new" })
            {
                try { if (File.Exists(left)) File.Delete(left); }
                catch { }   // the old version may still be closing: next time
            }
        }
    }
}
