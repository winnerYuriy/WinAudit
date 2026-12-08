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
            new PoliciesRules(),
        };

        /// <summary>Runs every rule, stores findings in their sections and returns them sorted
        /// Critical → Warning → Info → Ok, then by catalog order.</summary>
        public static List<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            foreach (var s in scan.Sections) s.Findings.Clear();
            var all = new List<Finding>();
            foreach (var rule in Registry)
                all.AddRange(rule.Evaluate(scan, now));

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

        public static string OverallRating(IEnumerable<Finding> findings)
        {
            var list = findings.ToList();
            if (list.Any(f => f.Severity == Severity.Critical)) return "Критично";
            if (list.Any(f => f.Severity == Severity.Warning)) return "Є ризики";
            return "Добре";
        }
    }
}
