using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Plain-language report for the PC owner.</summary>
    public static class ClientReportBuilder
    {
        public static string Build(ScanResult scan, ReportContext ctx)
        {
            var findings = scan.Sections.SelectMany(s => s.Findings).ToList();
            var ordered = findings.OrderByDescending(f => (int)f.Severity).ThenBy(f => SectionCatalog.IndexOf(f.Section)).ToList();
            var sb = new StringBuilder(32 * 1024);
            Html.Head(sb, "Звіт про безпеку комп'ютера");
            Html.Header(sb, scan, ctx, "Звіт про безпеку комп'ютера");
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

            if (!string.IsNullOrWhiteSpace(ctx.TechComment))
                sb.Append("<h2>Коментар майстра</h2>\n<div class=\"comment\">").Append(Html.EncodeMultiline(ctx.TechComment)).Append("</div>\n");

            Footer(sb, ctx);
            Html.Tail(sb);
            return sb.ToString();
        }

        internal static void Footer(StringBuilder sb, ReportContext ctx)
        {
            var st = ctx.Settings ?? new AppSettings();
            sb.Append("<footer>\n<div class=\"contacts\">");
            if (!string.IsNullOrWhiteSpace(st.TechnicianName)) sb.Append("<span>Майстер: ").Append(Html.Encode(st.TechnicianName)).Append("</span>");
            if (!string.IsNullOrWhiteSpace(st.Phone)) sb.Append("<span>Телефон: ").Append(Html.Encode(st.Phone)).Append("</span>");
            if (!string.IsNullOrWhiteSpace(st.Email)) sb.Append("<span>Пошта: ").Append(Html.Encode(st.Email)).Append("</span>");
            if (!string.IsNullOrWhiteSpace(st.Website)) sb.Append("<span>Сайт: ").Append(Html.Encode(st.Website)).Append("</span>");
            sb.Append("</div>\n<p class=\"note\">Створено WinAudit ").Append(Html.Encode(ctx.AppVersion ?? "")).Append(". Звіт не гарантує відсутності шкідливих програм.</p>\n</footer>\n");
        }
    }
}
