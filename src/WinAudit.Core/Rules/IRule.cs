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

        public static Finding F(string id, Severity sev, string title, string risk, string action, string detail, IEnumerable<object> evidence = null)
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

        public static Finding Ok(string id, string title, string detail, IEnumerable<object> evidence = null)
        {
            return F(id, Severity.Ok, title, null, null, detail, evidence);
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

        /// <summary>"Office 16, Office16ProPlusVL_KMS_Client edition" → "Office 16".</summary>
        public static string FriendlyProduct(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Продукт Microsoft";
            var n = name;
            var comma = n.IndexOf(',');
            if (comma > 0) n = n.Substring(0, comma);
            return n.Replace("(R)", "").Trim();
        }

        public static string Join(IEnumerable<string> items, int max = 5)
        {
            var list = new List<string>(items);
            var shown = list.Count > max ? list.GetRange(0, max) : list;
            var s = string.Join(", ", shown);
            if (list.Count > max) s += " та ще " + (list.Count - max);
            return s;
        }
    }
}
