using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core.Rules;

namespace WinAudit.Core
{
    public static class RulesEngine
    {
        private static readonly IRule[] Registry =
        {
            new LicenseRules(),
            new ProtectionRules(),
            new UpdatesRules(),
            new FirewallRules(),
            new NetworkRules(),
            new AccountsRules(),
            new SystemRules(),
            new AutostartRules(),
            new SoftwareRules(),
            new VersionRules(),
            new PoliciesRules(),
        };

        /// <summary>Runs every rule, fills the texts in the language, stores findings in their sections and returns them
        /// sorted Critical → Warning → Info → Ok, then by catalog order.</summary>
        public static List<Finding> Evaluate(ScanResult scan, DateTime now, string lang = "uk")
        {
            foreach (var s in scan.Sections) s.Findings.Clear();
            var all = new List<Finding>();
            foreach (var rule in Registry)
                all.AddRange(rule.Evaluate(scan, now, lang));
            foreach (var f in all) FillTexts(f, lang);

            var sorted = all
                .Select((f, i) => new { f, i })
                .OrderByDescending(x => (int)x.f.Severity)
                .ThenBy(x => SectionCatalog.IndexOf(x.f.Section))
                .ThenBy(x => x.i)
                .Select(x => x.f)
                .ToList();

            foreach (var f in sorted)
            {
                var sec = scan.Get(f.Section);
                if (sec != null) sec.Findings.Add(f);
            }
            return sorted;
        }

        /// <summary>Client texts from the catalog: &lt;key&gt;.title always, .risk and .action when the catalog has them.</summary>
        private static void FillTexts(Finding f, string lang)
        {
            if (f.TextKey == null) return;
            var args = f.TextArgs ?? new object[0];
            f.Client.Title = Texts.Get(lang, f.TextKey + ".title", args);
            f.Client.Risk = Texts.Has(lang, f.TextKey + ".risk") ? Texts.Get(lang, f.TextKey + ".risk", args) : null;
            f.Client.Action = Texts.Has(lang, f.TextKey + ".action") ? Texts.Get(lang, f.TextKey + ".action", args) : null;
        }

        /// <summary>critical, risk or good: a token, shown through Html.RatingLabel in the report language.</summary>
        public static string OverallRating(IEnumerable<Finding> findings)
        {
            var list = findings.ToList();
            if (list.Any(f => f.Severity == Severity.Critical)) return "critical";
            if (list.Any(f => f.Severity == Severity.Warning)) return "risk";
            return "good";
        }
    }
}
