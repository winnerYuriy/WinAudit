using System.Globalization;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>The version table lines of the reports: which table the scan used and, in the detailed report, every recognized program.</summary>
    internal static class VersionReport
    {
        /// <summary>"Program version table from 11.12.2026 (online)", or null when version checks did not run.</summary>
        public static string SourceLine(ScanResult scan, string lang)
        {
            var sw = scan.Get("software");
            if (scan.Versions == null || sw == null || !sw.Ok) return null;
            if (scan.Versions.Table == null || !scan.Versions.Generated.HasValue) return Texts.Get(lang, "report.versions.none");
            var date = scan.Versions.Generated.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            var line = Texts.Get(lang, scan.Versions.Source == "online" ? "report.versions.online" : "report.versions.embedded", date);
            // Pro with the online check on, but the downloaded table was not used: say why.
            var why = scan.Versions.Source != "online" ? scan.Versions.Reason : null;
            if (why != null && why != "notConfigured") line += " " + Texts.Get(lang, "report.versions.reason." + why);
            return line;
        }

        public static void Line(StringBuilder sb, ScanResult scan, string lang)
        {
            var line = SourceLine(scan, lang);
            if (line != null) sb.Append("<p class=\"muted\">").Append(Html.Encode(line)).Append("</p>\n");
        }

        public static void Table(StringBuilder sb, ScanResult scan, string lang)
        {
            if (SourceLine(scan, lang) == null) return;
            var all = SoftwareVersions.Evaluate(scan, scan.StartedAt);
            sb.Append("<h3>").Append(Texts.Get(lang, "report.versions.table.title")).Append("</h3>\n");
            Line(sb, scan, lang);
            if (all.Count == 0) return;
            sb.Append("<table>\n<tr>");
            foreach (var col in new[] { "program", "installed", "latest", "minSafe", "status" })
                sb.Append("<th>").Append(Texts.Get(lang, "report.versions.table." + col)).Append("</th>");
            sb.Append("</tr>\n");
            foreach (var s in all)
                sb.Append("<tr><td>").Append(Html.Encode(s.Program.Name)).Append("</td><td>").Append(Html.Encode(s.Installed))
                  .Append("</td><td>").Append(Html.Encode(s.Program.Latest)).Append("</td><td>").Append(Html.Encode(s.Program.MinSafe))
                  .Append("</td><td>").Append(Texts.Get(lang, "report.versions.status." + s.Status)).Append("</td></tr>\n");
            sb.Append("</table>\n");
        }
    }
}
