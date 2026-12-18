using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinAudit.Core.Rules
{
    /// <summary>Vulnerable, unsupported and outdated programs according to the scan's version table.</summary>
    internal sealed class VersionRules : IRule
    {
        public const int StaleTableDays = 60;

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            if (R.Data(scan, "software") == null || scan.Versions == null || scan.Versions.Table == null) yield break;
            var all = SoftwareVersions.Evaluate(scan, now);

            var vulnerable = all.Where(s => s.Status == "vulnerable").ToList();
            if (vulnerable.Count > 0)
                yield return R.F("sw.vulnerable", Severity.Warning, "Below the minimum safe version: " + string.Join("; ", vulnerable.Select(s => Line(s, lang))), Evidence(vulnerable), Names(vulnerable));

            var eol = all.Where(s => s.Status == "endOfLife").ToList();
            if (eol.Count > 0)
                yield return R.F("sw.endOfLife", Severity.Warning, "No longer supported: " + string.Join("; ", eol.Select(s => Label(s) + " (end of support " + s.Program.EndOfLife.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ")")), Evidence(eol), Names(eol));

            var outdated = all.Where(s => s.Status == "outdated").ToList();
            var important = outdated.Where(s => s.Program.OutdatedSeverity == Severity.Warning).ToList();
            var other = outdated.Where(s => s.Program.OutdatedSeverity != Severity.Warning).ToList();
            if (important.Count > 0)
                yield return R.F("sw.outdated.browser", Severity.Warning, "Newer version available: " + string.Join("; ", important.Select(Latest)), Evidence(important), Names(important));
            if (other.Count > 0)
                yield return R.F("sw.outdated", Severity.Info, "Newer version available: " + string.Join("; ", other.Select(Latest)), Evidence(other), Names(other));

            var generated = scan.Versions.Table.Generated;
            if ((now.Date - generated.Date).TotalDays > StaleTableDays)
                yield return R.F("sw.versions.stale", Severity.Info, "Version table generated " + generated.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " (" + scan.Versions.Source + ")",
                    null, generated.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
        }

        private static string Label(ProgramStatus s) { return s.Program.Name + " " + s.Installed; }

        private static object Names(List<ProgramStatus> list) { return R.Join(list.Select(Label)); }

        private static string Latest(ProgramStatus s) { return Label(s) + " → " + s.Program.Latest; }

        private static string Line(ProgramStatus s, string lang)
        {
            string note;
            if (!s.Program.MinSafeNote.TryGetValue(lang ?? "uk", out note)) s.Program.MinSafeNote.TryGetValue("en", out note);
            var cve = string.IsNullOrEmpty(s.Program.MinSafeCve) ? "" : s.Program.MinSafeCve;
            var why = string.Join(": ", new[] { cve, note ?? "" }.Where(x => x.Length > 0));
            return Label(s) + " < " + s.Program.MinSafe + (why.Length > 0 ? " (" + why + ")" : "");
        }

        private static IEnumerable<object> Evidence(List<ProgramStatus> list)
        {
            return list.Select(s => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { "program", s.Program.Name },
                { "installed", s.Installed },
                { "latest", s.Program.Latest },
                { "minSafe", s.Program.MinSafe },
                { "scope", s.Scope },
            });
        }
    }
}
