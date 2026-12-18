using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class SystemRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "system");
            if (d == null) yield break;

            if (Facts.Bool(d, "secureBoot") == false)
                yield return R.F("sys.secureBoot.off", Severity.Warning,
                    "Confirm-SecureBootUEFI = False");

            var sysDrive = Facts.Str(d, "systemDrive") ?? "C:";
            var bl = Facts.List(d, "bitlocker").Where(b => string.Equals(Facts.Str(b, "mount"), sysDrive, StringComparison.OrdinalIgnoreCase) &&
                                                         !string.Equals(Facts.Str(b, "protection"), "On", StringComparison.OrdinalIgnoreCase)).ToList();
            if (bl.Count > 0)
                yield return R.F("sys.bitlocker.off", Severity.Warning,
                    "BitLocker on " + sysDrive + ": protection=" + Facts.Str(bl[0], "protection") + ", status=" + Facts.Str(bl[0], "status"), bl);

            if (Facts.Bool(d, "hvci") == true && Facts.Bool(d, "vbsRunning") == true)
                yield return R.Ok("sys.hvci.ok",
                    "VBS running, HVCI enabled.");

            if (Facts.Bool(d, "autorunRestricted") == false)
                yield return R.F("sys.autorun.open", Severity.Info,
                    "AutoRun is not restricted (NoDriveTypeAutoRun != 255).");
            if (Facts.Bool(d, "tpm.present") == false)
                yield return R.F("sys.tpm.missing", Severity.Info,
                    "Get-Tpm: no TPM present.", new object[] { Facts.Obj(d, "tpm") });
            if (Facts.Bool(d, "lsaPpl") == false)
                yield return R.F("sys.lsa.off", Severity.Info,
                    "LSA protection (RunAsPPL) is not enabled.");

            if (Facts.Bool(d, "wshEnabled") == true)
                yield return R.F("sys.wsh", Severity.Info,
                    "Windows Script Host Enabled != 0.");
        }
    }
}
