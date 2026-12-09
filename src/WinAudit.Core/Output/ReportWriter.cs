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
        // The Ukrainian names; other languages come from the texts catalog.
        public const string ReportsDir = "Звіти";
        public const string ClientFile = "Короткий-звіт.html";
        public const string TechFile = "Детальний-звіт.html";
        public const string DataFile = "data.json";
        private const int MaxClientLength = 40;
        private static readonly char[] Illegal = { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };

        public static string ReportsDirName(string lang) { return Texts.Get(lang, "file.reports"); }
        public static string ClientFileName(string lang) { return Texts.Get(lang, "file.client"); }
        public static string TechFileName(string lang) { return Texts.Get(lang, "file.tech"); }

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

        /// <summary>Writes the bundle to &lt;base&gt;\Звіти (Reports)\&lt;folderName&gt;; uses fallbackBase when preferredBase is not writable.
        /// Returns the folder written. Null parts are skipped. Files are UTF-8 with BOM.</summary>
        public static string Write(ReportBundle b, string folderName, string preferredBase, string fallbackBase, string lang = "uk")
        {
            string dir = TryPrepare(preferredBase, folderName, lang);
            if (dir == null) dir = TryPrepare(fallbackBase, folderName, lang);
            if (dir == null) throw new IOException(Texts.Get(lang, "error.reports.folder", preferredBase, fallbackBase));
            var enc = new UTF8Encoding(true);
            if (b.ClientHtml != null) File.WriteAllText(Path.Combine(dir, ClientFileName(lang)), b.ClientHtml, enc);
            if (b.TechHtml != null) File.WriteAllText(Path.Combine(dir, TechFileName(lang)), b.TechHtml, enc);
            if (b.DataJson != null) File.WriteAllText(Path.Combine(dir, DataFile), b.DataJson, enc);
            return dir;
        }

        public static string CopyClientToDesktop(string clientHtmlPath, string desktopDir, string folderName, string lang = "uk")
        {
            Directory.CreateDirectory(desktopDir);
            var target = Path.Combine(desktopDir, Texts.Get(lang, "file.desktop", folderName));
            File.Copy(clientHtmlPath, target, true);
            return target;
        }

        /// <summary>Creates a fresh report folder (adds _2, _3… if it exists) and checks it is writable.</summary>
        private static string TryPrepare(string baseDir, string folderName, string lang)
        {
            if (string.IsNullOrWhiteSpace(baseDir)) return null;
            try
            {
                var parent = Path.Combine(baseDir, ReportsDirName(lang));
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
