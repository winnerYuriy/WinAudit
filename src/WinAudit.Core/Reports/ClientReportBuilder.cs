using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Plain-language report for the PC owner.</summary>
    public static class ClientReportBuilder
    {
        public const string Title = "Короткий звіт про безпеку комп'ютера";

        public static string Build(ScanResult scan, ReportContext ctx)
        {
            var findings = scan.Sections.SelectMany(s => s.Findings).ToList();
            var ordered = findings.OrderByDescending(f => (int)f.Severity).ThenBy(f => SectionCatalog.IndexOf(f.Section)).ToList();
            var sb = new StringBuilder(32 * 1024);
            Html.Head(sb, Title);
            Html.Header(sb, scan, ctx, Title);
            Html.Rating(sb, findings);

            var problems = ordered.Where(f => f.Severity == Severity.Critical || f.Severity == Severity.Warning).ToList();
            if (problems.Count > 0)
            {
                sb.Append("<h2>Що потребує уваги</h2>\n");
                foreach (var f in problems)
                {
                    var cls = f.Severity == Severity.Critical ? "critical" : "warning";
                    sb.Append("<article class=\"card ").Append(cls).Append("\">\n<h3><span class=\"badge ").Append(cls).Append("\">")
                      .Append(Html.SeverityLabel(f.Severity)).Append("</span>").Append(Html.Encode(f.Client.Title)).Append("</h3>\n");
                    if (!string.IsNullOrWhiteSpace(f.Client.Risk))
                        sb.Append("<p><span class=\"label\">Чим загрожує:</span> ").Append(Html.Encode(f.Client.Risk)).Append("</p>\n");
                    if (!string.IsNullOrWhiteSpace(f.Client.Action))
                        sb.Append("<p><span class=\"label\">Що робити:</span> ").Append(Html.Encode(f.Client.Action)).Append("</p>\n");
                    sb.Append("</article>\n");
                }
                if (ctx.IsPro)
                    sb.Append("<p class=\"muted\">Покрокові інструкції «Як виправити» — у детальному звіті.</p>\n");
                else
                    sb.Append("<section class=\"pro\">\n<h3>Як виправити ці проблеми?</h3>\n<p>У ").Append(ProductInfo.ProName)
                      .Append(" — детальний звіт з покроковими інструкціями до кожної проблеми.</p>\n<p>")
                      .Append(Html.Encode(ProductInfo.PurchaseContacts)).Append("</p>\n</section>\n");
            }

            var ok = ordered.Where(f => f.Severity == Severity.Ok).ToList();
            if (ok.Count > 0)
            {
                sb.Append("<h2>Що в порядку</h2>\n<ul class=\"ok\">\n");
                foreach (var f in ok) sb.Append("<li>").Append(Html.Encode(f.Client.Title)).Append("</li>\n");
                sb.Append("</ul>\n");
            }

            var failed = scan.Sections.Where(s => !s.Ok).ToList();
            if (failed.Count > 0)
            {
                sb.Append("<h2>Не вдалося перевірити</h2>\n<ul class=\"plain\">\n");
                foreach (var s in failed) sb.Append("<li>").Append(Html.Encode(s.Title ?? s.Section)).Append("</li>\n");
                sb.Append("</ul>\n<p class=\"muted\">Ці частини комп'ютера не вдалося перевірити, тому про них нічого не можна сказати.</p>\n");
            }


            Footer(sb, ctx);
            Html.Tail(sb);
            return sb.ToString();
        }

        internal static void Footer(StringBuilder sb, ReportContext ctx, bool showLicense = false)
        {
            sb.Append("<footer>\n");
            if (showLicense && !string.IsNullOrWhiteSpace(ctx.LicensedTo))
                sb.Append("<div class=\"contacts\"><span>Ліцензія: ").Append(Html.Encode(ctx.LicensedTo)).Append("</span></div>\n");
            sb.Append("<p class=\"note\">Створено WinAudit ").Append(Html.Encode(ctx.AppVersion ?? "")).Append(". Звіт не гарантує відсутності шкідливих програм.</p>\n</footer>\n");
        }
    }
}
