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

        public static string SeverityLabel(Severity s)
        {
            switch (s)
            {
                case Severity.Critical: return "Критично";
                case Severity.Warning: return "Попередження";
                case Severity.Info: return "Інформація";
                default: return "Добре";
            }
        }

        public static string Summary(IEnumerable<Finding> findings)
        {
            var list = findings.ToList();
            int c = list.Count(f => f.Severity == Severity.Critical);
            int w = list.Count(f => f.Severity == Severity.Warning);
            if (c == 0 && w == 0) return "Серйозних проблем не знайдено.";
            return "Знайдено " + c + " " + Plural(c, "критичну проблему", "критичні проблеми", "критичних проблем") +
                   " і " + w + " " + Plural(w, "попередження", "попередження", "попереджень") + ".";
        }

        public static void Head(StringBuilder sb, string title)
        {
            sb.Append("<!DOCTYPE html>\n<html lang=\"uk\">\n<head>\n<meta charset=\"utf-8\">\n")
              .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
              .Append("<title>").Append(Encode(title)).Append("</title>\n<style>\n").Append(BaseCss).Append("</style>\n").Append(CopyScript).Append("</head>\n<body>\n<main>\n");
        }

        public static void Header(StringBuilder sb, ScanResult scan, ReportContext ctx, string reportTitle)
        {
            sb.Append("<header class=\"top\">\n<div class=\"head-text\">\n");
            sb.Append("<h1>").Append(Encode(reportTitle)).Append("</h1>\n<div class=\"meta\">");
            sb.Append("<span>Дата: ").Append(scan.StartedAt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)).Append("</span>");
            sb.Append("<span>Комп'ютер: ").Append(Encode(ctx.MachineLabel(scan))).Append("</span>");
            sb.Append("</div>\n</div>\n</header>\n");
        }

        public static void Rating(StringBuilder sb, List<Finding> findings)
        {
            var rating = RulesEngine.OverallRating(findings);
            sb.Append("<section class=\"rating ").Append(RatingClass(rating)).Append("\">\n<div class=\"rating-label\">Загальна оцінка</div>\n<div class=\"rating-value\">")
              .Append(Encode(rating)).Append("</div>\n<p>").Append(Encode(Summary(findings))).Append("</p>\n</section>\n");
        }

        public static void Tail(StringBuilder sb)
        {
            sb.Append("</main>\n</body>\n</html>\n");
        }

        private const string CopyScript = "<script>function copyCmd(b){var t=b.parentNode.querySelector('pre').innerText;"
            + "if(navigator.clipboard){navigator.clipboard.writeText(t);}else{var a=document.createElement('textarea');a.value=t;document.body.appendChild(a);a.select();document.execCommand('copy');a.remove();}"
            + "b.textContent='Скопійовано';setTimeout(function(){b.textContent='Копіювати';},1500);}</script>\n";

        public const string BaseCss = @"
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
