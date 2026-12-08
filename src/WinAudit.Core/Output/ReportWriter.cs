using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace WinAudit.Core
{
    public sealed class ReportBundle
    {
        public string ClientHtml;
        public string TechHtml;
        public string DataJson;
    }

    public static class ReportWriter
    {
        public const string ReportsDirName = "Звіти";
        public const string ClientFile = "Звіт-для-клієнта.html";
        public const string TechFile = "Технічний-звіт.html";
        public const string DataFile = "data.json";
        private const int MaxClientLength = 40;
        private static readonly char[] Illegal = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        public static string FolderName(string machine, DateTime at, string client)
        {
            var name = Sanitize(machine) + "_" + at.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture);
            var c = Sanitize(client);
            if (c.Length > MaxClientLength) c = c.Substring(0, MaxClientLength).TrimEnd(' ', '.');
            return c.Length > 0 ? name + "_" + c : name;
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s.Trim())
                sb.Append(ch < 32 || Array.IndexOf(Illegal, ch) >= 0 ? '_' : ch);
            return sb.ToString().TrimEnd(' ', '.');
        }

        /// <summary>Writes the bundle to &lt;base&gt;\Звіти\&lt;folderName&gt;; uses fallbackBase when preferredBase is not writable.
        /// Returns the folder written. Null parts are skipped. Files are UTF-8 with BOM.</summary>
        public static string Write(ReportBundle b, string folderName, string preferredBase, string fallbackBase)
        {
            string dir = TryPrepare(preferredBase, folderName);
            if (dir == null) dir = TryPrepare(fallbackBase, folderName);
            if (dir == null) throw new IOException("Не вдалося створити папку для звітів ні в «" + preferredBase + "», ні в «" + fallbackBase + "».");
            var enc = new UTF8Encoding(true);
            if (b.ClientHtml != null) File.WriteAllText(Path.Combine(dir, ClientFile), b.ClientHtml, enc);
            if (b.TechHtml != null) File.WriteAllText(Path.Combine(dir, TechFile), b.TechHtml, enc);
            if (b.DataJson != null) File.WriteAllText(Path.Combine(dir, DataFile), b.DataJson, enc);
            return dir;
        }

        public static string CopyClientToDesktop(string clientHtmlPath, string desktopDir, string folderName)
        {
            Directory.CreateDirectory(desktopDir);
            var target = Path.Combine(desktopDir, "Звіт-для-клієнта_" + folderName + ".html");
            File.Copy(clientHtmlPath, target, true);
            return target;
        }

        /// <summary>Creates a fresh report folder (adds _2, _3… if it exists) and checks it is writable.</summary>
        private static string TryPrepare(string baseDir, string folderName)
        {
            if (string.IsNullOrWhiteSpace(baseDir)) return null;
            try
            {
                var parent = Path.Combine(baseDir, ReportsDirName);
                var dir = Path.Combine(parent, folderName);
                for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(parent, folderName + "_" + i);
                Directory.CreateDirectory(dir);
                var probe = Path.Combine(dir, ".write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return dir;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
