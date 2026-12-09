using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    /// <summary>Rules for the policies section: one finding per group of policies that weaken protection,
    /// and one Info finding listing the Windows features turned off by policies.</summary>
    internal sealed class PoliciesRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "policies");
            if (d == null) yield break;
            var items = PolicyCatalog.Classify(Facts.List(d, "entries"), lang);

            foreach (var g in PolicyCatalog.Groups)
            {
                var hits = items.Where(i => i.Kind == PolicyKind.Problem && i.Group == g.Id).ToList();
                if (hits.Count == 0) continue;
                var detail = string.Join("; ", hits.Select(i => i.Key + " " + i.Name + "=" + i.Value));
                yield return R.F(g.Id, g.Severity, detail, hits.Select(i => PolicyCatalog.Row(i, lang)));
            }

            var tweaks = items.Where(i => i.Kind == PolicyKind.Tweak).ToList();
            if (tweaks.Count > 0)
                yield return R.F("pol.tweaks", Severity.Info,
                    "Policies that turn off features: " + string.Join("; ", tweaks.Select(i => i.Name + "=" + i.Value)),
                    tweaks.Select(i => PolicyCatalog.Row(i, lang)), tweaks.Count);
        }
    }
}
