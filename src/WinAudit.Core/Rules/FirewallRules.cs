using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class FirewallRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "firewall");
            if (d == null) yield break;
            var off = Facts.List(d, "profiles").Where(p => Facts.Bool(p, "enabled") == false).ToList();
            var third = Facts.List(d, "thirdPartyFirewalls").Where(f => Facts.Bool(f, "enabled") == true).ToList();
            if (off.Count > 0 && third.Count == 0)
                yield return R.F("fw.off", Severity.Warning,
                    "Disabled profiles: " + string.Join(", ", off.Select(p => Facts.Str(p, "name"))) + "; no third-party firewall enabled.", off);
            else
                yield return R.OkK("fw.ok", third.Count > 0 ? "fw.ok.third" : "fw.ok",
                    third.Count > 0 ? "Third-party firewall enabled: " + string.Join(", ", third.Select(f => Facts.Str(f, "name"))) : "All Windows Firewall profiles enabled.",
                    null, third.Count > 0 ? Facts.Str(third[0], "name") : null);

            var allow = Facts.List(d, "profiles").Where(p => Facts.Bool(p, "enabled") == true
                && string.Equals(Facts.Str(p, "defaultInbound"), "Allow", StringComparison.OrdinalIgnoreCase)).ToList();
            if (allow.Count > 0 && !R.InDomain(scan))
                yield return R.F("fw.inbound.allow", Severity.Warning,
                    "Inbound connections are allowed by default in: " + string.Join(", ", allow.Select(p => Facts.Str(p, "name"))) + ".",
                    allow, R.Join(allow.Select(p => Facts.Str(p, "name"))));
        }
    }
}