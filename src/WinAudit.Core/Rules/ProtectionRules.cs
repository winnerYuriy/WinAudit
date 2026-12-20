using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class ProtectionRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "protection");
            if (d == null) yield break;

            var av = Facts.List(d, "avProducts");
            var enabled = av.Where(a => Facts.Bool(a, "enabled") == true).ToList();
            var defender = Facts.Obj(d, "defender");
            long sigAge = Facts.Int(defender, "signatureAgeDays") ?? 0;
            bool defenderOnly = enabled.Count > 0 && enabled.All(a => R.Has(Facts.Str(a, "name"), "Defender"));
            bool defenderStale = defenderOnly && defender != null && sigAge > 7;
            bool normalMode = defender != null && string.Equals(Facts.Str(defender, "mode"), "Normal", StringComparison.OrdinalIgnoreCase);
            bool realtimeOff = normalMode && Facts.Bool(defender, "realTime") == false;
            bool anyUpToDate = enabled.Any(a => Facts.Bool(a, "upToDate") == true);
            // Windows itself says some antivirus is on: Security Center's own health answer, or Defender
            // stepping aside (passive mode) for another antivirus. Then an empty product list is a reading gap, not an unprotected PC.
            string wscHealth = Facts.Str(d, "wscAvHealth");
            string amMode = Facts.Str(d, "amRunningMode") ?? Facts.Str(defender, "mode");
            bool windowsSaysAvOn = string.Equals(wscHealth, "good", StringComparison.OrdinalIgnoreCase)
                || (amMode != null && amMode.IndexOf("Passive", StringComparison.OrdinalIgnoreCase) >= 0);

            var avServices = Facts.List(d, "avServices").Where(a => !string.IsNullOrEmpty(Facts.Str(a, "vendor"))).ToList();

            if (enabled.Count == 0 && windowsSaysAvOn)
                yield return R.F("prot.av.unlisted", Severity.Info,
                    "Security Center lists no enabled antivirus, but Windows reports antivirus protection as on (health: "
                    + (wscHealth ?? "n/a") + ", Defender mode: " + (amMode ?? "n/a") + ")"
                    + (Facts.Str(d, "scError") != null ? "; Security Center query failed: " + Facts.Str(d, "scError") : "") + ".", av);
            else if (enabled.Count == 0 && avServices.Count > 0)
                yield return R.F("prot.av.notRegistered", Severity.Warning,
                    "Security Center lists no enabled antivirus, but signed antivirus services are running: "
                    + string.Join(", ", avServices.Select(a => Facts.Str(a, "vendor") + " (" + Facts.Str(a, "service") + ")")) + ".",
                    avServices, R.Join(avServices.Select(a => Facts.Str(a, "vendor"))));
            else if (enabled.Count == 0)
                yield return R.F("prot.av.none", Severity.Critical,
                    "No enabled antivirus registered in Security Center"
                    + (Facts.Str(d, "scError") != null ? " (query failed: " + Facts.Str(d, "scError") + ")" : "") + ".", av);
            else if (!anyUpToDate || defenderStale)
                yield return R.F("prot.av.outdated", Severity.Critical,
                    defenderStale ? "Defender signatures are " + sigAge + " days old (> 7)." : "No enabled antivirus reports up-to-date signatures.",
                    enabled);
            else if (!realtimeOff)
            {
                var good = enabled.First(a => Facts.Bool(a, "upToDate") == true);
                yield return R.Ok("prot.ok",
                    "Enabled and up to date: " + string.Join(", ", enabled.Select(a => Facts.Str(a, "name"))), enabled, Facts.Str(good, "name"));
            }

            if (realtimeOff)
                yield return R.F("prot.realtime.off", Severity.Warning, "Defender is the active antivirus but real-time protection is off.", new object[] { defender });
            if (normalMode && Facts.Bool(defender, "tamperProtected") == false)
                yield return R.F("prot.tamper.off", Severity.Info, "Defender tamper protection is off.", new object[] { defender });
            if (string.Equals(Facts.Str(d, "smartScreen"), "Off", StringComparison.OrdinalIgnoreCase) && !R.InDomain(scan))
                yield return R.F("prot.smartscreen.off", Severity.Info, "SmartScreen is set to Off.");

            var active = Facts.List(d, "threats").Where(t => Facts.Bool(t, "active") == true).ToList();
            if (active.Count > 0)
                yield return R.F("prot.threats.active", Severity.Critical,
                    "Active threats: " + string.Join(", ", active.Select(t => Facts.Str(t, "name"))), active);

            var excl = new List<object>();
            foreach (var key in new[] { "paths", "processes", "extensions" })
                excl.AddRange(Facts.List(d, "exclusions." + key).Where(x => x is string && !((string)x).StartsWith("N/A", StringComparison.Ordinal)));
            if (excl.Count > 0)
                yield return R.F("prot.exclusions", Severity.Warning,
                    "Defender exclusions: " + string.Join("; ", excl.Cast<string>()), excl);
        }
    }
}
