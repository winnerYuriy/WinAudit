using System;
using System.Collections.Generic;

namespace WinAudit.Core.Rules
{
    /// <summary>A rule turns the facts of one or more sections into 0..n findings.</summary>
    public interface IRule
    {
        IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now);
    }

    /// <summary>Helpers shared by rule classes.</summary>
    internal static class R
    {
        /// <summary>Data of a section that ran successfully, otherwise null (rules then stay silent).</summary>
        public static Dictionary<string, object> Data(ScanResult scan, string section)
        {
            var s = scan.Get(section);
            return s != null && s.Ok ? s.Data : null;
        }

        /// <summary>A finding whose texts are the catalog keys &lt;id&gt;.title, .risk, .action with args for {0}, {1}…</summary>
        public static Finding F(string id, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            return FK(id, id, sev, detail, evidence, args);
        }

        /// <summary>Like F, for an id with several texts depending on the facts: textKey names the variant.</summary>
        public static Finding FK(string id, string textKey, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            var f = FText(id, sev, null, null, null, detail, evidence);
            f.TextKey = textKey;
            f.TextArgs = args ?? new object[0];
            return f;
        }

        public static Finding Ok(string id, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            return FK(id, id, Severity.Ok, detail, evidence, args);
        }

        public static Finding OkK(string id, string textKey, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            return FK(id, textKey, Severity.Ok, detail, evidence, args);
        }

        /// <summary>Old style, Ukrainian texts written in the rule; goes away once every rule uses keys.</summary>
        public static Finding FText(string id, Severity sev, string title, string risk, string action, string detail, IEnumerable<object> evidence = null)
        {
            var section = id.Split('.')[0];
            return new Finding
            {
                Id = id,
                Section = SectionFor(section),
                Severity = sev,
                Client = new ClientText { Title = title, Risk = risk, Action = action },
                Tech = new TechInfo { Detail = detail, Evidence = evidence != null ? new List<object>(evidence) : new List<object>() }
            };
        }

        public static Finding OkText(string id, string title, string detail, IEnumerable<object> evidence = null)
        {
            return FText(id, Severity.Ok, title, null, null, detail, evidence);
        }

        /// <summary>Maps the id prefix to the catalog section id.</summary>
        private static string SectionFor(string prefix)
        {
            switch (prefix)
            {
                case "lic": return "license";
                case "prot": return "protection";
                case "upd": return "updates";
                case "fw": return "firewall";
                case "net": return "network";
                case "acc": return "accounts";
                case "sys": return "system";
                case "auto": return "autostart";
                case "sw": return "software";
                case "br": return "browsers";
                case "pol": return "policies";
                default: return prefix;
            }
        }

        public static bool Has(string s, string sub)
        {
            return s != null && s.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>"Office 16, Office16ProPlusVL_KMS_Client edition" → "Office 16"; no name → "Microsoft product" in the report language.</summary>
        public static object FriendlyProduct(string name)
        {
            if (string.IsNullOrEmpty(name)) return new TextRef("common.msProduct");
            return FriendlyProductText(name);
        }

        public static string FriendlyProductText(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Продукт Microsoft";
            var n = name;
            var comma = n.IndexOf(',');
            if (comma > 0) n = n.Substring(0, comma);
            return n.Replace("(R)", "").Trim();
        }

        /// <summary>"a, b, c" or, past max items, "a, b, c, d, e and 2 more" in the report language.</summary>
        public static object Join(IEnumerable<string> items, int max = 5)
        {
            var list = new List<string>(items);
            if (list.Count <= max) return string.Join(", ", list);
            return new TextRef("common.list", string.Join(", ", list.GetRange(0, max)), list.Count - max);
        }

        public static string JoinText(IEnumerable<string> items, int max = 5)
        {
            var list = new List<string>(items);
            var shown = list.Count > max ? list.GetRange(0, max) : list;
            var s = string.Join(", ", shown);
            if (list.Count > max) s += " та ще " + (list.Count - max);
            return s;
        }
    }
}
