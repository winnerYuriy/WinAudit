using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>Detailed report for the technician: all findings, evidence and raw data.</summary>
    public static class TechReportBuilder
    {
        public static string TitleIn(string lang) { return Texts.Get(lang, "report.tech.title"); }

        public static string Build(ScanResult scan, ReportContext ctx)
        {
            var findings = scan.Sections.SelectMany(s => s.Findings)
                .OrderByDescending(f => (int)f.Severity).ThenBy(f => SectionCatalog.IndexOf(f.Section)).ToList();
            var lang = ctx.Lang;
            var title = TitleIn(lang);
            var sb = new StringBuilder(256 * 1024);
            Html.Head(sb, title, lang);
            Html.Header(sb, scan, ctx, title);
            Html.Rating(sb, findings, lang);

            sb.Append("<h2>").Append(Texts.Get(lang, "report.tech.summary")).Append("</h2>\n<table>\n<tr><th>").Append(Texts.Get(lang, "report.tech.col.level"))
              .Append("</th><th>").Append(Texts.Get(lang, "report.tech.col.section")).Append("</th><th>Id</th><th>").Append(Texts.Get(lang, "report.tech.col.brief")).Append("</th></tr>\n");
            foreach (var f in findings)
            {
                var cls = f.Severity.ToString().ToLowerInvariant();
                sb.Append("<tr><td><span class=\"badge ").Append(cls).Append("\">").Append(Html.SeverityLabel(f.Severity, lang)).Append("</span></td><td>")
                  .Append(Html.Encode(SectionTitle(scan, f.Section))).Append("</td><td><code>").Append(Html.Encode(f.Id)).Append("</code></td><td>")
                  .Append(Html.Encode(f.Client.Title)).Append("</td></tr>\n");
            }
            sb.Append("</table>\n");


            foreach (var sec in scan.Sections.OrderBy(s => SectionCatalog.IndexOf(s.Section)))
            {
                sb.Append("<h2>").Append(Html.Encode(sec.Title ?? sec.Section)).Append("</h2>\n");
                if (!sec.Ok)
                {
                    sb.Append("<article class=\"card critical\"><p><span class=\"label\">").Append(Texts.Get(lang, "report.failed")).Append(":</span> ")
                      .Append(Html.Encode(sec.Error)).Append("</p></article>\n");
                    continue;
                }
                foreach (var f in sec.Findings.OrderByDescending(x => (int)x.Severity))
                {
                    var cls = f.Severity.ToString().ToLowerInvariant();
                    sb.Append("<article class=\"card ").Append(cls).Append("\">\n<h3><span class=\"badge ").Append(cls).Append("\">")
                      .Append(Html.SeverityLabel(f.Severity, lang)).Append("</span>").Append(Html.Encode(f.Client.Title))
                      .Append(" <code class=\"muted\">").Append(Html.Encode(f.Id)).Append("</code></h3>\n");
                    if (!string.IsNullOrWhiteSpace(f.Tech.Detail))
                        sb.Append("<div class=\"detail\">").Append(Html.Encode(f.Tech.Detail)).Append("</div>\n");
                    if (f.Tech.Evidence != null && f.Tech.Evidence.Count > 0) Table(sb, f.Tech.Evidence, lang);
                    if (f.Severity == Severity.Critical || f.Severity == Severity.Warning) Fix(sb, f, ctx);
                    sb.Append("</article>\n");
                }
                if (sec.Section == "policies") OtherPolicies(sb, sec, lang);
                RawData(sb, sec, lang);
            }

            sb.Append("<h2>").Append(Texts.Get(lang, "report.tech.info")).Append("</h2>\n<table>\n<tr><th>").Append(Texts.Get(lang, "report.tech.col.section"))
              .Append("</th><th>").Append(Texts.Get(lang, "report.tech.col.state")).Append("</th><th>").Append(Texts.Get(lang, "report.tech.col.duration"))
              .Append("</th><th>").Append(Texts.Get(lang, "report.tech.col.error")).Append("</th></tr>\n");
            foreach (var sec in scan.Sections.OrderBy(s => SectionCatalog.IndexOf(s.Section)))
                sb.Append("<tr><td>").Append(Html.Encode(sec.Title ?? sec.Section)).Append("</td><td>").Append(Texts.Get(lang, sec.Ok ? "report.tech.done" : "report.tech.error"))
                  .Append("</td><td>").Append((sec.DurationMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture))
                  .Append("</td><td>").Append(Html.Encode(sec.Error)).Append("</td></tr>\n");
            sb.Append("</table>\n<p class=\"muted\">").Append(Texts.Get(lang, "report.tech.version")).Append(": ").Append(Html.Encode(ctx.AppVersion ?? scan.AppVersion)).Append("</p>\n");

            ClientReportBuilder.Footer(sb, ctx, showLicense: true);
            Html.Tail(sb);
            return sb.ToString();
        }

        private static void Fix(StringBuilder sb, Finding f, ReportContext ctx)
        {
            var guide = (ctx.Guides ?? RemediationPack.Empty).Get(f.Id);
            if (guide == null)
            {
                sb.Append("<p class=\"muted\">").Append(Texts.Get(ctx.Lang, "report.tech.noguide")).Append("</p>\n");
                return;
            }
            sb.Append("<details class=\"fix\" open><summary>").Append(Texts.Get(ctx.Lang, "report.tech.fix")).Append("</summary>\n")
              .Append(GuideMarkdown.ToHtml(guide, ctx.Lang)).Append("</details>\n");
        }

        private static string SectionTitle(ScanResult scan, string id)
        {
            var s = scan.Get(id);
            if (s != null && s.Title != null) return s.Title;
            var info = SectionCatalog.Find(id);
            return info != null ? info.Title : id;
        }

        /// <summary>Policies that need no attention: known ones at harmless values, ones assessed in other
        /// sections and ones the catalog does not know. Problems and tweaks are already shown as findings.</summary>
        private static void OtherPolicies(StringBuilder sb, SectionResult sec, string lang)
        {
            var rows = PolicyCatalog.Classify(Facts.List(sec.Data, "entries"))
                .Where(i => i.Kind == PolicyKind.Covered || i.Kind == PolicyKind.Default || i.Kind == PolicyKind.Unknown)
                .Select(i => (object)new Dictionary<string, object>
                {
                    { Texts.Get(lang, "report.tech.policies.col.name"), i.Name },
                    { Texts.Get(lang, "report.tech.policies.col.value"), i.Value },
                    { Texts.Get(lang, "report.tech.policies.col.note"), i.Kind == PolicyKind.Unknown ? Texts.Get(lang, "report.tech.policies.unknown") : i.Meaning },
                    { Texts.Get(lang, "report.tech.policies.col.key"), i.Key },
                }).ToList();
            if (rows.Count == 0) return;
            sb.Append("<details>\n<summary>").Append(Texts.Get(lang, "report.tech.policies.title", rows.Count)).Append("</summary>\n")
              .Append("<p class=\"muted\">").Append(Texts.Get(lang, "report.tech.policies.note")).Append("</p>\n");
            Table(sb, rows, lang);
            sb.Append("</details>\n");
        }

        private static void RawData(StringBuilder sb, SectionResult sec, string lang)
        {
            if (sec.Data == null || sec.Data.Count == 0) return;
            sb.Append("<details>\n<summary>").Append(Texts.Get(lang, "report.tech.raw")).Append("</summary>\n")
              .Append("<p class=\"muted\">").Append(Texts.Get(lang, "report.tech.raw.note")).Append("</p>\n");
            var scalars = new List<KeyValuePair<string, object>>();
            foreach (var kv in sec.Data)
            {
                var list = kv.Value as List<object>;
                var obj = kv.Value as Dictionary<string, object>;
                if (list != null)
                {
                    sb.Append("<h3>").Append(Html.Encode(kv.Key)).Append(" <span class=\"muted\">(").Append(list.Count).Append(")</span></h3>\n");
                    if (list.Count > 0) Table(sb, list, lang); else sb.Append("<p class=\"muted\">").Append(Texts.Get(lang, "report.tech.empty")).Append("</p>\n");
                }
                else if (obj != null)
                {
                    sb.Append("<h3>").Append(Html.Encode(kv.Key)).Append("</h3>\n");
                    KeyValueTable(sb, obj, lang);
                }
                else scalars.Add(kv);
            }
            if (scalars.Count > 0)
            {
                sb.Append("<h3>").Append(Texts.Get(lang, "report.tech.values")).Append("</h3>\n");
                KeyValueTable(sb, scalars, lang);
            }
            sb.Append("</details>\n");
        }

        private static void KeyValueTable(StringBuilder sb, IEnumerable<KeyValuePair<string, object>> items, string lang)
        {
            sb.Append("<table>\n");
            foreach (var kv in items)
                sb.Append("<tr><th>").Append(Html.Encode(kv.Key)).Append("</th><td>").Append(Html.Encode(Cell(kv.Value, lang))).Append("</td></tr>\n");
            sb.Append("</table>\n");
        }

        /// <summary>Table of objects (columns = union of keys) or a list of plain values.</summary>
        private static void Table(StringBuilder sb, List<object> rows, string lang)
        {
            if (!rows.Any(r => r is Dictionary<string, object>))
            {
                sb.Append("<ul class=\"plain\">\n");
                foreach (var r in rows) sb.Append("<li>").Append(Html.Encode(Cell(r, lang))).Append("</li>\n");
                sb.Append("</ul>\n");
                return;
            }
            var cols = new List<string>();
            foreach (var r in rows.OfType<Dictionary<string, object>>())
                foreach (var k in r.Keys) if (!cols.Contains(k)) cols.Add(k);
            // Cells as text; columns of short single-word values (dates, versions, numbers) must not wrap.
            var cells = rows.Select(r =>
            {
                var d = r as Dictionary<string, object>;
                return cols.Select(c =>
                {
                    object v = null;
                    if (d != null) d.TryGetValue(c, out v);
                    else if (c == cols[0]) v = r;
                    return Cell(v, lang);
                }).ToArray();
            }).ToList();
            var noWrap = cols.Select((c, i) => cells.Any(row => row[i].Length > 0)
                && cells.All(row => row[i].Length <= ShortCell && !row[i].Any(char.IsWhiteSpace))).ToArray();

            sb.Append("<table>\n<tr>");
            for (int i = 0; i < cols.Count; i++)
                sb.Append(noWrap[i] ? "<th class=\"nw\">" : "<th>").Append(Html.Encode(cols[i])).Append("</th>");
            sb.Append("</tr>\n");
            foreach (var row in cells)
            {
                sb.Append("<tr>");
                for (int i = 0; i < cols.Count; i++)
                    sb.Append(noWrap[i] ? "<td class=\"nw\">" : "<td>").Append(Html.Encode(row[i])).Append("</td>");
                sb.Append("</tr>\n");
            }
            sb.Append("</table>\n");
        }

        private const int ShortCell = 20;

        private static string Cell(object v, string lang)
        {
            if (v == null) return "";
            if (v is string) return (string)v;
            if (v is bool) return Texts.Get(lang, (bool)v ? "common.yes" : "common.no");
            var list = v as List<object>;
            if (list != null && list.All(x => !(x is Dictionary<string, object>) && !(x is List<object>)))
                return string.Join(", ", list.Select(x => Cell(x, lang)));
            if (list != null || v is Dictionary<string, object>) return Json.Serialize(v);
            return System.Convert.ToString(v, CultureInfo.InvariantCulture);
        }
    }
}
