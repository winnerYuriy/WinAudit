using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using WinAudit.Core.Rules;

namespace WinAudit.Core
{
    /// <summary>A program of the version table found on the PC, with its worst installed copy.</summary>
    public sealed class ProgramStatus
    {
        public VersionProgram Program;
        public string Installed;
        public string Scope;
        /// <summary>"vulnerable", "endOfLife", "outdated", "unknown" (version not comparable) or "current".</summary>
        public string Status;
    }

    /// <summary>Matches the installed programs of the software section against the scan's version table.</summary>
    public static class SoftwareVersions
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

        public static List<ProgramStatus> Evaluate(ScanResult scan, DateTime now)
        {
            var result = new List<ProgramStatus>();
            var table = scan.Versions != null ? scan.Versions.Table : null;
            var data = R.Data(scan, "software");
            if (table == null || data == null) return result;
            var installed = Facts.List(data, "programs");

            foreach (var p in table.Programs)
            {
                ProgramStatus worst = null;
                try
                {
                    foreach (var item in installed)
                    {
                        if (!Matches(Facts.Str(item, "name"), p.Match)) continue;
                        if (!string.IsNullOrEmpty(p.Publisher) && !Matches(Facts.Str(item, "publisher"), p.Publisher)) continue;
                        var version = Facts.Str(item, "version");
                        var st = new ProgramStatus { Program = p, Installed = version, Scope = Facts.Str(item, "scope"), Status = StatusOf(p, version, now) };
                        if (worst == null || Rank(st.Status) > Rank(worst.Status)) worst = st;
                    }
                }
                catch (ArgumentException) { continue; }          // a broken pattern
                catch (RegexMatchTimeoutException) { continue; } // a pattern that backtracks too long
                if (worst != null) result.Add(worst);
            }
            return result;
        }

        private static bool Matches(string value, string pattern)
        {
            return !string.IsNullOrEmpty(value) && Regex.IsMatch(value, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        }

        private static string StatusOf(VersionProgram p, string version, DateTime now)
        {
            if (!string.IsNullOrEmpty(p.MinSafe) && VersionNumber.Compare(version, p.MinSafe, p.Parts) < 0) return "vulnerable";
            if (p.EndOfLife.HasValue && now.Date > p.EndOfLife.Value.Date) return "endOfLife";
            if (VersionNumber.Parse(version) == null) return "unknown";
            if (!string.IsNullOrEmpty(p.Latest) && p.LatestSince.HasValue && VersionNumber.Compare(version, p.Latest, p.Parts) < 0
                && (now.Date - p.LatestSince.Value.Date).TotalDays > p.OutdatedAfterDays) return "outdated";
            return "current";
        }

        private static int Rank(string status)
        {
            switch (status)
            {
                case "vulnerable": return 4;
                case "endOfLife": return 3;
                case "outdated": return 2;
                case "unknown": return 1;
                default: return 0;
            }
        }
    }
}
