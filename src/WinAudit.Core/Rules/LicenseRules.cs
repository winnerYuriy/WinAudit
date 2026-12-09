using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class LicenseRules : IRule
    {
        private static readonly string[] ActivationExes = { "SppExtComObj.exe", "sppsvc.exe", "osppsvc.exe" };

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "license");
            if (d == null) yield break;
            bool domain = Facts.Bool(d, "partOfDomain") == true;

            foreach (var p in Facts.List(d, "products"))
            {
                var name = Facts.Str(p, "name");
                var product = R.FriendlyProduct(name);
                bool kms = Facts.Bool(p, "kmsClient") == true;
                long grace = Facts.Int(p, "graceDays") ?? 0;
                var host = (Facts.Str(p, "kmsHost") ?? "").Trim();
                var detail = name + ": channel=" + Facts.Str(p, "channel") + ", keyChannel=" + Facts.Str(p, "keyChannel") +
                             ", status=" + Facts.Str(p, "status") + ", graceDays=" + grace + ", kmsHost=" + (host.Length == 0 ? "<empty>" : host);

                if (kms && !domain)
                    yield return R.F("lic.kms.home", Severity.Critical, "KMS client activation on a non-domain PC. " + detail, new[] { p }, product);
                if (kms && domain)
                    yield return R.F("lic.kms.domain", Severity.Info, "KMS client on a domain-joined PC. " + detail, new[] { p }, product);
                if (kms && grace > 400)
                    yield return R.F("lic.kms38", Severity.Critical, "KMS38-style grace period (" + grace + " days > 400). " + detail, new[] { p }, product);
                if (host.StartsWith("127.", StringComparison.Ordinal) || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                    yield return R.F("lic.kms.local", Severity.Critical, "KMS host points to the local machine. " + detail, new[] { p }, product);
                if (!string.Equals(Facts.Str(p, "status"), "Licensed", StringComparison.OrdinalIgnoreCase))
                    yield return R.F("lic.notActivated", Severity.Warning, "Product status is not Licensed. " + detail, new[] { p }, product);
                if (name != null && name.StartsWith("Windows", StringComparison.OrdinalIgnoreCase) && !kms &&
                    string.Equals(Facts.Str(p, "status"), "Licensed", StringComparison.OrdinalIgnoreCase))
                    yield return R.Ok("lic.ok", detail, new[] { p });
            }

            var evidence = new List<object>();
            evidence.AddRange(Facts.List(d, "activatorFiles"));
            evidence.AddRange(Facts.List(d, "activatorTasks"));
            evidence.AddRange(Facts.List(d, "activatorServices"));
            evidence.AddRange(Facts.List(d, "defenderExclusions"));
            evidence.AddRange(Facts.List(d, "ifeoHooks").Where(h => ActivationExes.Any(e => string.Equals(e, Facts.Str(h, "exe"), StringComparison.OrdinalIgnoreCase))));
            if (evidence.Count > 0)
                yield return R.F("lic.activator", Severity.Critical,
                    "Activator artifacts: files/tasks/services/Defender exclusions/IFEO hooks on activation binaries (" + evidence.Count + " items).", evidence);

            var blocked = Facts.List(d, "hostsBlocked").Select(x => x as string).Where(x => x != null).ToList();
            if (blocked.Any(b => R.Has(b, "microsoft")))
                yield return R.F("lic.hosts.ms", Severity.Critical,
                    "hosts blocks " + blocked.Count + " license/activation host(s): " + string.Join(", ", blocked), blocked.Cast<object>());
            else if (blocked.Count > 0)
                yield return R.F("lic.hosts.other", Severity.Warning,
                    "hosts blocks " + blocked.Count + " license/activation host(s): " + string.Join(", ", blocked), blocked.Cast<object>());

            var repacks = Facts.List(d, "repacks");
            if (repacks.Count > 0)
                yield return R.F("lic.repack", Severity.Warning,
                    "Uninstall entries with RePack/crack publishers: " + string.Join("; ", repacks.Select(r => Facts.Str(r, "name") + " [" + Facts.Str(r, "publisher") + "]")), repacks,
                    repacks.Count, R.Join(repacks.Select(r => Facts.Str(r, "name"))));

            // Old versions that are mostly installed cracked: a hint for the technician only (Info is not in the client report).
            var old = Facts.List(d, "pirateProne");
            if (old.Count > 0)
                yield return R.F("lic.oldPirateProne", Severity.Info,
                    "Old versions often installed cracked (verify the license): " + string.Join("; ", old.Select(r => Facts.Str(r, "name") + " " + Facts.Str(r, "version"))), old,
                    old.Count);
        }
    }
}
