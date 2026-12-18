using System;
using System.Collections.Generic;

namespace WinAudit.Core.Rules
{
    /// <summary>A rule turns the facts of one or more sections into 0..n findings. Client texts are catalog keys filled
    /// in by RulesEngine; lang is for evidence that is itself text (policy explanations).</summary>
    public interface IRule
    {
        IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang);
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

        /// <summary>True only when the license section ran and the computer is part of a domain: there, firewall and
        /// SmartScreen defaults come from the organisation's policy and are not the owner's to change.</summary>
        public static bool InDomain(ScanResult scan)
        {
            var d = Data(scan, "license");
            return d != null && Facts.Bool(d, "partOfDomain") == true;
        }

        /// <summary>A finding whose texts are the catalog keys &lt;id&gt;.title, .risk, .action with args for {0}, {1}…</summary>
        public static Finding F(string id, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            return FK(id, id, sev, detail, evidence, args);
        }

        /// <summary>Like F, for an id with several texts depending on the facts: textKey names the variant.</summary>
        public static Finding FK(string id, string textKey, Severity sev, string detail, IEnumerable<object> evidence = null, params object[] args)
        {
            var f = New(id, sev, detail, evidence);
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

        private static Finding New(string id, Severity sev, string detail, IEnumerable<object> evidence)
        {
            var section = id.Split('.')[0];
            return new Finding
            {
                Id = id,
                Section = SectionFor(section),
                Severity = sev,
                Client = new ClientText(),
                Tech = new TechInfo { Detail = detail, Evidence = evidence != null ? new List<object>(evidence) : new List<object>() }
            };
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
    }
}
