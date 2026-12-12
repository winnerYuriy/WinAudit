using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Plain-language report for the PC owner.</summary>
    public static class ClientReportBuilder
    {
        public static string TitleIn(string lang) { return Texts.Get(lang, "report.client.title"); }

        public static string Build(ScanResult scan, ReportContext ctx)
        {
            var findings = scan.Sections.SelectMany(s => s.Findings).ToList();
            var ordered = findings.OrderByDescending(f => (int)f.Severity).ThenBy(f => SectionCatalog.IndexOf(f.Section)).ToList();
            var lang = ctx.Lang;
            var title = TitleIn(lang);
            var sb = new StringBuilder(32 * 1024);
            Html.Head(sb, title, lang);
            Html.Header(sb, scan, ctx, title);
            Html.Rating(sb, findings, lang);

            var problems = ordered.Where(f => f.Severity == Severity.Critical || f.Severity == Severity.Warning).ToList();
            if (problems.Count > 0)
            {
                sb.Append("<h2>").Append(Texts.Get(lang, "report.attention")).Append("</h2>\n");
                foreach (var f in problems)
                {
                    var cls = f.Severity == Severity.Critical ? "critical" : "warning";
                    sb.Append("<article class=\"card ").Append(cls).Append("\">\n<h3><span class=\"badge ").Append(cls).Append("\">")
                      .Append(Html.SeverityLabel(f.Severity, lang)).Append("</span>").Append(Html.Encode(f.Client.Title)).Append("</h3>\n");
                    if (!string.IsNullOrWhiteSpace(f.Client.Risk))
                        sb.Append("<p><span class=\"label\">").Append(Texts.Get(lang, "report.risk")).Append("</span> ").Append(Html.Encode(f.Client.Risk)).Append("</p>\n");
                    if (!string.IsNullOrWhiteSpace(f.Client.Action))
                        sb.Append("<p><span class=\"label\">").Append(Texts.Get(lang, "report.action")).Append("</span> ").Append(Html.Encode(f.Client.Action)).Append("</p>\n");
                    sb.Append("</article>\n");
                }
                if (ctx.IsPro)
                    sb.Append("<p class=\"muted\">").Append(Texts.Get(lang, "report.fix.in.tech")).Append("</p>\n");
                else
                    sb.Append("<section class=\"pro\">\n<h3>").Append(Texts.Get(lang, "report.pro.title")).Append("</h3>\n<p>")
                      .Append(Texts.Get(lang, "report.pro.text", ProductInfo.ProName)).Append("</p>\n<p>")
                      .Append(Html.Encode(ProductInfo.Contacts(lang))).Append("</p>\n</section>\n");
            }

            var ok = ordered.Where(f => f.Severity == Severity.Ok).ToList();
            if (ok.Count > 0)
            {
                sb.Append("<h2>").Append(Texts.Get(lang, "report.ok")).Append("</h2>\n<ul class=\"ok\">\n");
                foreach (var f in ok) sb.Append("<li>").Append(Html.Encode(f.Client.Title)).Append("</li>\n");
                sb.Append("</ul>\n");
            }

            var failed = scan.Sections.Where(s => !s.Ok).ToList();
            if (failed.Count > 0)
            {
                sb.Append("<h2>").Append(Texts.Get(lang, "report.failed")).Append("</h2>\n<ul class=\"plain\">\n");
                foreach (var s in failed) sb.Append("<li>").Append(Html.Encode(Html.SectionTitle(s.Section, s.Title, lang))).Append("</li>\n");
                sb.Append("</ul>\n<p class=\"muted\">").Append(Texts.Get(lang, "report.failed.note")).Append("</p>\n");
            }

            VersionReport.Line(sb, scan, lang);
            Footer(sb, ctx);
            Html.Tail(sb);
            return sb.ToString();
        }

        internal static void Footer(StringBuilder sb, ReportContext ctx, bool showLicense = false)
        {
            sb.Append("<footer>\n");
            if (showLicense && !string.IsNullOrWhiteSpace(ctx.LicensedTo))
                sb.Append("<div class=\"contacts\"><span>").Append(Texts.Get(ctx.Lang, "report.license")).Append(": ").Append(Html.Encode(ctx.LicensedTo)).Append("</span></div>\n");
            sb.Append("<p class=\"note\">").Append(Texts.Get(ctx.Lang, "report.footer", Html.Encode(ctx.AppVersion ?? ""))).Append("</p>\n</footer>\n");
        }
    }
}
