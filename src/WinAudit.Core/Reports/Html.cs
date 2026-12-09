using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WinAudit.Core
{
    public static class Html
    {
        public static string Encode(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (var c in s)
            {
                switch (c)
                {
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '&': sb.Append("&amp;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>Encodes and turns line breaks into &lt;br&gt;.</summary>
        public static string EncodeMultiline(string s)
        {
            return Encode((s ?? "").Replace("\r\n", "\n").Trim()).Replace("\n", "<br>");
        }

        /// <summary>Ukrainian plural: 1 проблема, 2–4 проблеми, 5+ проблем.</summary>
        public static string Plural(long n, string one, string few, string many)
        {
            var n10 = n % 10; var n100 = n % 100;
            if (n10 == 1 && n100 != 11) return one;
            if (n10 >= 2 && n10 <= 4 && (n100 < 12 || n100 > 14)) return few;
            return many;
        }

        public static string RatingClass(string rating)
        {
            switch (rating)
            {
                case "Критично": return "critical";
                case "Є ризики": return "risk";
                default: return "good";
            }
        }

        /// <summary>The overall rating (RulesEngine.OverallRating keeps its Ukrainian values) as shown in a language.</summary>
        public static string RatingLabel(string rating, string lang = "uk")
        {
            return Texts.Get(lang, "report.rating." + RatingClass(rating));
        }

        /// <summary>Section name in the report language; a section the catalog does not know keeps the title it was scanned with.</summary>
        public static string SectionTitle(string id, string scannedTitle, string lang = "uk")
        {
            var info = SectionCatalog.Find(id);
            return info != null ? info.TitleIn(lang) : (scannedTitle ?? id);
        }

        public static string SeverityLabel(Severity s, string lang = "uk")
        {
            switch (s)
            {
                case Severity.Critical: return Texts.Get(lang, "severity.critical");
                case Severity.Warning: return Texts.Get(lang, "severity.warning");
                case Severity.Info: return Texts.Get(lang, "severity.info");
                default: return Texts.Get(lang, "severity.ok");
            }
        }

        public static string Summary(IEnumerable<Finding> findings, string lang = "uk")
        {
            var list = findings.ToList();
            int c = list.Count(f => f.Severity == Severity.Critical);
            int w = list.Count(f => f.Severity == Severity.Warning);
            if (c == 0 && w == 0) return Texts.Get(lang, "report.summary.none");
            return Texts.Get(lang, "report.summary.counts", Texts.Plural(lang, "report.plural.critical", c), Texts.Plural(lang, "report.plural.warning", w));
        }

        /// <summary>Report date: 04.12.2026 14:27 in Ukrainian, 4 Dec 2026 14:27 in English.</summary>
        public static string Date(DateTime at, string lang = "uk")
        {
            return at.ToString(lang == LanguageChoice.En ? "d MMM yyyy HH:mm" : "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        }

        public static void Head(StringBuilder sb, string title, string lang = "uk")
        {
            sb.Append("<!DOCTYPE html>\n<html lang=\"").Append(lang == LanguageChoice.En ? "en" : "uk").Append("\">\n<head>\n<meta charset=\"utf-8\">\n")
              .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
              .Append("<title>").Append(Encode(title)).Append("</title>\n<style>\n").Append(BaseCss).Append("</style>\n").Append(CopyScript(lang)).Append("</head>\n<body>\n<main>\n");
        }

        // Catalog texts are our own: inserted as written (the Ukrainian ones carry apostrophes the reports never encoded).
        public static void Header(StringBuilder sb, ScanResult scan, ReportContext ctx, string reportTitle)
        {
            var lang = ctx.Lang;
            sb.Append("<header class=\"top\">\n<div class=\"head-text\">\n");
            sb.Append("<h1>").Append(Encode(reportTitle)).Append("</h1>\n<div class=\"meta\">");
            sb.Append("<span>").Append(Texts.Get(lang, "report.date")).Append(": ").Append(Date(scan.StartedAt, lang)).Append("</span>");
            sb.Append("<span>").Append(Texts.Get(lang, "report.computer")).Append(": ").Append(Encode(ctx.MachineLabel(scan))).Append("</span>");
            sb.Append("</div>\n</div>\n</header>\n");
        }

        public static void Rating(StringBuilder sb, List<Finding> findings, string lang = "uk")
        {
            var rating = RulesEngine.OverallRating(findings);
            sb.Append("<section class=\"rating ").Append(RatingClass(rating)).Append("\">\n<div class=\"rating-label\">").Append(Texts.Get(lang, "report.rating"))
              .Append("</div>\n<div class=\"rating-value\">")
              .Append(Encode(RatingLabel(rating, lang))).Append("</div>\n<p>").Append(Encode(Summary(findings, lang))).Append("</p>\n</section>\n");
        }

        public static void Tail(StringBuilder sb)
        {
            sb.Append("</main>\n</body>\n</html>\n");
        }

        private static string CopyScript(string lang)
        {
            return "<script>function copyCmd(b){var t=b.parentNode.querySelector('pre').innerText;"
                + "if(navigator.clipboard){navigator.clipboard.writeText(t);}else{var a=document.createElement('textarea');a.value=t;document.body.appendChild(a);a.select();document.execCommand('copy');a.remove();}"
                + "b.textContent='" + Texts.Get(lang, "report.copied") + "';setTimeout(function(){b.textContent='" + Texts.Get(lang, "report.copy") + "';},1500);}</script>\n";
        }

        /// <summary>Report styles with \n line ends whatever the checkout's line endings.</summary>
        public static readonly string BaseCss = Css.Replace("\r\n", "\n");

        private const string Css = @"
*{box-sizing:border-box}
body{margin:0;background:#f4f5f7;color:#1f2933;font:15px/1.55 'Segoe UI',system-ui,-apple-system,Roboto,Arial,sans-serif}
main{max-width:880px;margin:0 auto;padding:24px 16px 40px}
h1{font-size:24px;margin:2px 0 6px}
h2{font-size:19px;margin:30px 0 12px}
h3{font-size:16px;margin:18px 0 8px}
.top{display:flex;gap:18px;align-items:center;background:#fff;border-radius:12px;padding:18px 20px;box-shadow:0 1px 3px rgba(0,0,0,.08)}
.logo{max-height:64px;max-width:160px}
.service{font-weight:600;color:#52606d}
.meta{display:flex;flex-wrap:wrap;gap:6px 18px;color:#52606d;font-size:14px}
.rating{margin:18px 0;border-radius:12px;padding:18px 22px;color:#fff}
.rating p{margin:6px 0 0;font-size:16px}
.rating-label{font-size:13px;text-transform:uppercase;letter-spacing:.06em;opacity:.9}
.rating-value{font-size:32px;font-weight:700;line-height:1.2}
.rating.critical{background:#c62828}
.rating.risk{background:#e67e00}
.rating.good{background:#2e7d32}
.card{background:#fff;border-radius:10px;padding:14px 18px;margin:0 0 12px;border-left:6px solid #9aa5b1;box-shadow:0 1px 3px rgba(0,0,0,.08);break-inside:avoid;page-break-inside:avoid}
.card.critical{border-left-color:#c62828}
.card.warning{border-left-color:#e67e00}
.card.info{border-left-color:#4c7bd9}
.card.ok{border-left-color:#2e7d32}
.card h3{margin:0 0 6px}
.card p{margin:4px 0}
.badge{display:inline-block;white-space:nowrap;font-size:12px;font-weight:600;border-radius:10px;padding:1px 9px;margin-right:8px;color:#fff;background:#9aa5b1;vertical-align:middle}
.badge.critical{background:#c62828}.badge.warning{background:#e67e00}.badge.info{background:#4c7bd9}.badge.ok{background:#2e7d32}
.label{font-weight:600}
ul.ok{list-style:none;padding:0;margin:0;background:#fff;border-radius:10px;box-shadow:0 1px 3px rgba(0,0,0,.08)}
ul.ok li{padding:9px 16px;border-bottom:1px solid #eef0f2}
ul.ok li:last-child{border-bottom:0}
ul.ok li:before{content:'\2714';color:#2e7d32;font-weight:700;margin-right:10px}
ul.plain{background:#fff;border-radius:10px;padding:10px 16px 10px 34px;margin:0}
.comment{background:#fffbea;border:1px solid #f0d878;border-radius:10px;padding:14px 18px}
.fix{background:#f3f8f3;border:1px solid #cfe3cf;border-radius:8px;padding:6px 12px;margin-top:10px}
.fix summary{color:#1b5e20}
.fix h4{margin:12px 0 4px;font-size:15px}
.cmd{position:relative;margin:6px 0}
.cmd pre{background:#1f2933;color:#e4e7eb;border-radius:6px;padding:10px 12px;padding-right:96px;overflow-x:auto;font-size:13px;white-space:pre-wrap}
.copy{position:absolute;top:6px;right:6px;font-size:12px;padding:3px 8px;border:1px solid #9aa5b1;border-radius:4px;background:#f5f7fa;cursor:pointer}
.pro{background:#eef6ff;border:1px solid #b6d4fe;border-radius:10px;padding:12px 18px;margin-top:20px}
footer{margin-top:32px;padding-top:14px;border-top:1px solid #d9dde2;color:#52606d;font-size:14px}
footer .contacts span{margin-right:16px;display:inline-block}
.note{font-style:italic}
table{width:100%;border-collapse:collapse;background:#fff;font-size:13px;margin:6px 0 12px}
th,td{border:1px solid #d9dde2;padding:4px 7px;text-align:left;vertical-align:top;word-break:break-word}
th{background:#eef0f2}
.nw{white-space:nowrap;word-break:normal}
details{background:#fff;border-radius:10px;padding:8px 14px;margin:8px 0}
summary{cursor:pointer;font-weight:600}
.detail{font-family:Consolas,'Courier New',monospace;font-size:13px;background:#f4f5f7;border-radius:6px;padding:6px 9px;white-space:pre-wrap;word-break:break-word}
.muted{color:#7b8794}
@media (max-width:600px){main{padding:12px 8px}.top{flex-direction:column;align-items:flex-start}.rating-value{font-size:26px}table{font-size:12px}}
@media print{
 @page{size:A4;margin:14mm}
 body{background:#fff;font-size:12pt}
 main{max-width:none;padding:0}
 .top,.card,ul.ok,details,table,ul.plain{box-shadow:none}
 .top{border:1px solid #d9dde2}
 .card{border:1px solid #d9dde2;border-left-width:6px}
 .rating{-webkit-print-color-adjust:exact;print-color-adjust:exact}
 details{border:1px solid #d9dde2}
 h2{break-after:avoid;page-break-after:avoid}
}
";
    }
}
