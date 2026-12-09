using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class AutostartRules : IRule
    {
        private const string OrphanFlag = "file missing";
        private const string DisguiseFlag = "NON-MICROSOFT FILE IN \\Microsoft\\";
        private const string UserFolderFlag = "runs from user-writable folder";

        /// <summary>A validly signed program whose only flag is the user folder (OneDrive, browser updaters).</summary>
        private static bool IsSignedUserFolderOnly(object task)
        {
            var flags = Facts.List(task, "flags").OfType<string>().ToList();
            var signer = Facts.Str(task, "signer") ?? "";
            return flags.Count > 0 && flags.All(f => f == UserFolderFlag) && signer.Length > 0
                && !signer.StartsWith("UNSIGNED", StringComparison.OrdinalIgnoreCase)
                && signer != "FILE NOT FOUND" && signer != "NO PATH";
        }

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "autostart");
            if (d == null) yield break;

            var tasks = Facts.List(d, "suspiciousTasks");
            var disguised = tasks.Where(t => Facts.List(t, "flags").OfType<string>().Any(f => f.StartsWith(DisguiseFlag, StringComparison.OrdinalIgnoreCase))).ToList();
            var orphans = tasks.Except(disguised).Where(t => Facts.List(t, "flags").OfType<string>().All(f => f.StartsWith(OrphanFlag, StringComparison.OrdinalIgnoreCase))).ToList();
            var other = tasks.Except(disguised).Except(orphans).Where(t => !IsSignedUserFolderOnly(t)).ToList();
            if (disguised.Count > 0)
                yield return R.F("auto.disguisedTask", Severity.Critical,
                    "Tasks in \\Microsoft\\ running non-Microsoft files: " + string.Join("; ", disguised.Select(t => Facts.Str(t, "task"))), disguised);
            if (other.Count > 0)
                yield return R.F("auto.suspiciousTasks", Severity.Warning,
                    "Heuristically flagged tasks: " + string.Join("; ", other.Select(t => Facts.Str(t, "task") + " [" + string.Join(", ", Facts.List(t, "flags").OfType<string>()) + "]")), other, other.Count);

            if (orphans.Count > 0)
                yield return R.F("auto.orphanTasks", Severity.Info,
                    "Tasks whose action file is missing: " + string.Join("; ", orphans.Select(t => Facts.Str(t, "task"))), orphans, orphans.Count);

            var unsigned = new List<object>();
            // Startup entries and services only: running processes are not autostart, and the unsigned
            // WinAudit.exe itself is always among them.
            foreach (var key in new[] { "startup", "services" })
                unsigned.AddRange(Facts.List(d, key).Where(x => (Facts.Str(x, "signer") ?? "").StartsWith("UNSIGNED", StringComparison.OrdinalIgnoreCase)));
            if (unsigned.Count > 0)
                yield return R.F("auto.unsigned", Severity.Warning,
                    "Unsigned startup entries/services: " + string.Join("; ", unsigned.Select(x => Facts.Str(x, "name"))), unsigned, unsigned.Count);

            var unsignedProcs = Facts.List(d, "processes").Where(x => (Facts.Str(x, "signer") ?? "").StartsWith("UNSIGNED", StringComparison.OrdinalIgnoreCase)).ToList();
            if (unsignedProcs.Count > 0)
                yield return R.F("auto.unsignedProcesses", Severity.Info,
                    "Running unsigned processes: " + string.Join("; ", unsignedProcs.Select(x => Facts.Str(x, "name"))), unsignedProcs, unsignedProcs.Count);

            var unq = Facts.List(d, "unquotedServices");
            if (unq.Count > 0)
                yield return R.F("auto.unquoted", Severity.Info,
                    "Unquoted service paths with spaces: " + string.Join("; ", unq.Select(x => Facts.Str(x, "name"))), unq, unq.Count);
        }
    }
}
