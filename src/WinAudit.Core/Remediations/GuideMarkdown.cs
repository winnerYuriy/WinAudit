using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace WinAudit.Core
{
    /// <summary>Minimal Markdown for guides: "## " headings, "1. " and "- " lists, ```powershell blocks with a copy button,
    /// **bold**, `code`, paragraphs. Everything is HTML-encoded first.</summary>
    public static class GuideMarkdown
    {
        private static readonly Regex Ordered = new Regex(@"^\d+\.\s+(.*)$");
        private static readonly Regex Bold = new Regex(@"\*\*(.+?)\*\*");
        private static readonly Regex Code = new Regex("`([^`]+)`");

        public static string ToHtml(string markdown, string lang = "uk")
        {
            var sb = new StringBuilder();
            var lines = (markdown ?? "").Replace("\r\n", "\n").Split('\n');
            string list = null;
            var para = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd();
                var t = line.TrimStart();
                if (t.StartsWith("```"))
                {
                    Flush(sb, para, ref list);
                    var code = new List<string>();
                    for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```"); i++) code.Add(lines[i].TrimEnd());
                    sb.Append("<div class=\"cmd\"><button type=\"button\" class=\"copy\" onclick=\"copyCmd(this)\">").Append(Texts.Get(lang, "report.copy")).Append("</button><pre>")
                      .Append(Html.Encode(string.Join("\n", code))).Append("</pre></div>\n");
                    continue;
                }
                if (t.Length == 0) { Flush(sb, para, ref list); continue; }
                if (t.StartsWith("## ")) { Flush(sb, para, ref list); sb.Append("<h4>").Append(Inline(t.Substring(3))).Append("</h4>\n"); continue; }
                var m = Ordered.Match(t);
                string item = null, kind = null;
                if (m.Success) { item = m.Groups[1].Value; kind = "ol"; }
                else if (t.StartsWith("- ")) { item = t.Substring(2); kind = "ul"; }
                if (item != null)
                {
                    FlushPara(sb, para);
                    if (list != kind) { CloseList(sb, ref list); sb.Append("<").Append(kind).Append(">"); list = kind; }
                    sb.Append("<li>").Append(Inline(item)).Append("</li>");
                    continue;
                }
                CloseList(sb, ref list);
                para.Add(t);
            }
            Flush(sb, para, ref list);
            return sb.ToString();
        }

        private static string Inline(string text)
        {
            var e = Html.Encode(text);
            e = Bold.Replace(e, "<b>$1</b>");
            return Code.Replace(e, "<code>$1</code>");
        }

        private static void Flush(StringBuilder sb, List<string> para, ref string list)
        {
            FlushPara(sb, para);
            CloseList(sb, ref list);
        }

        private static void FlushPara(StringBuilder sb, List<string> para)
        {
            if (para.Count == 0) return;
            sb.Append("<p>").Append(Inline(string.Join(" ", para))).Append("</p>\n");
            para.Clear();
        }

        private static void CloseList(StringBuilder sb, ref string list)
        {
            if (list == null) return;
            sb.Append("</").Append(list).Append(">\n");
            list = null;
        }
    }
}
