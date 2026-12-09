using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class FirewallRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "firewall");
            if (d == null) yield break;
            var off = Facts.List(d, "profiles").Where(p => Facts.Bool(p, "enabled") == false).ToList();
            var third = Facts.List(d, "thirdPartyFirewalls").Where(f => Facts.Bool(f, "enabled") == true).ToList();
            if (off.Count > 0 && third.Count == 0)
                yield return R.FText("fw.off", Severity.Warning,
                    "Брандмауер вимкнений",
                    "Без брандмауера будь-хто в мережі може звертатися до програм на комп'ютері.",
                    "Увімкнути брандмауер Windows для всіх мереж.",
                    "Disabled profiles: " + string.Join(", ", off.Select(p => Facts.Str(p, "name"))) + "; no third-party firewall enabled.", off);
            else
                yield return R.OkText("fw.ok",
                    third.Count > 0 ? "Брандмауер " + Facts.Str(third[0], "name") + " працює" : "Брандмауер Windows увімкнений",
                    third.Count > 0 ? "Third-party firewall enabled: " + string.Join(", ", third.Select(f => Facts.Str(f, "name"))) : "All Windows Firewall profiles enabled.");
        }
    }
}
