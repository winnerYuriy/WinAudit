using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class UpdatesRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "updates");
            if (d == null) yield break;
            long? au = Facts.Int(d, "auOptions");
            var startType = Facts.Str(d, "wuService.startType");
            bool disabled = au == 1 || string.Equals(startType, "Disabled", StringComparison.OrdinalIgnoreCase);
            bool notify = au == 2;

            if (disabled)
                yield return R.F("upd.disabled", Severity.Critical,
                    "AUOptions=" + (au.HasValue ? au.ToString() : "<not set>") + ", wuauserv start=" + startType);
            if (notify)
                yield return R.F("upd.notifyOnly", Severity.Warning,
                    "Policy AUOptions=2 (notify before download).");

            var last = Facts.Str(d, "lastSecurityUpdate");
            DateTime lastDate = DateTime.MinValue;
            bool known = last != null && DateTime.TryParseExact(last.Length >= 10 ? last.Substring(0, 10) : last, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out lastDate);
            bool stale = !known || (now.Date - lastDate.Date).TotalDays > 60;
            if (stale)
                yield return R.FK("upd.stale", known ? "upd.stale" : "upd.stale.unknown", Severity.Warning,
                    known ? "Last security update installed " + last + " (" + (int)(now.Date - lastDate.Date).TotalDays + " days ago)." : "No security update date found.");

            var pendingNode = Facts.Get(d, "pending") as List<object>;
            if (pendingNode != null)
            {
                var nonDrivers = pendingNode.OfType<string>().Where(p => !IsDriver(p)).ToList();
                if (nonDrivers.Count > 0)
                    yield return R.F("upd.pending", Severity.Warning,
                        "Pending (non-driver): " + string.Join("; ", nonDrivers), nonDrivers.Cast<object>(), nonDrivers.Count);
            }

            if (Facts.Bool(d, "isWindows10") == true)
                yield return R.F("upd.win10", Severity.Warning,
                    Facts.Str(d, "osCaption") + " " + Facts.Str(d, "displayVersion") + " build " + Facts.Str(d, "build"));

            if (!disabled && !notify && !stale)
                yield return R.Ok("upd.ok", "Last security update " + last + ", AUOptions not restrictive.");
        }

        /// <summary>Driver updates look like "Vendor - Class - date - version".</summary>
        private static bool IsDriver(string title)
        {
            var parts = title.Split(new[] { " - " }, StringSplitOptions.None);
            return parts.Length >= 4;
        }
    }
}
