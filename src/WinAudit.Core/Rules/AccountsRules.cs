using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class AccountsRules : IRule
    {
        private const int StaleDays = 90;

        /// <summary>Whole calendar days since the last logon exceed the limit; an unknown or unreadable date is never stale.</summary>
        private static bool IsStale(string lastLogon, DateTime now)
        {
            DateTime t;
            if (string.IsNullOrEmpty(lastLogon) ||
                !DateTime.TryParse(lastLogon, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t)) return false;
            return (now.Date - t.Date).Days > StaleDays;
        }

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now, string lang)
        {
            var d = R.Data(scan, "accounts");
            if (d == null) yield break;
            var uac = Facts.Obj(d, "uac");
            if (Facts.Int(d, "uac.enableLua") == 0)
                yield return R.F("acc.uac.off", Severity.Critical,
                    "EnableLUA=0", new object[] { uac });
            else if (Facts.Int(d, "uac.consentAdmin") == 0)
                yield return R.F("acc.uac.silent", Severity.Warning,
                    "ConsentPromptBehaviorAdmin=0", new object[] { uac });

            if (Facts.Int(d, "uac.secureDesktop") == 0 && Facts.Int(d, "uac.enableLua") != 0)
                yield return R.F("acc.uac.noSecureDesktop", Severity.Info,
                    "PromptOnSecureDesktop=0", new object[] { uac });

            if (Facts.Bool(d, "plaintextPassword") == true)
                yield return R.F("acc.plaintextPassword", Severity.Critical,
                    "Winlogon DefaultPassword present.");
            if (Facts.Bool(d, "autoAdminLogon") == true)
                yield return R.F("acc.autologon", Severity.Warning,
                    "Winlogon AutoAdminLogon=1.");

            var noPwd = Facts.List(d, "users").Where(u => Facts.Bool(u, "enabled") == true && Facts.Bool(u, "isAdmin") == true && Facts.Bool(u, "passwordRequired") == false).ToList();
            if (noPwd.Count > 0)
                // PasswordRequired=False (UF_PASSWD_NOTREQD) is set on many healthy OOBE / Microsoft-account
                // admins, so it is not proof of an empty password: tech-only Info.
                yield return R.F("acc.admin.noPassword", Severity.Info,
                    "Enabled admin accounts with PasswordRequired=False (flag only, often set by Windows setup; verify manually): " + string.Join(", ", noPwd.Select(u => Facts.Str(u, "name"))), noPwd);

            var stale = Facts.List(d, "users").Where(u => Facts.Bool(u, "enabled") == true && IsStale(Facts.Str(u, "lastLogon"), now)).ToList();
            if (stale.Count > 0)
                yield return R.F("acc.stale", Severity.Info,
                    "Enabled accounts with no logon for more than " + StaleDays + " days: " + string.Join(", ", stale.Select(u => Facts.Str(u, "name") + " (" + Facts.Str(u, "lastLogon") + ")")),
                    stale, R.Join(stale.Select(u => Facts.Str(u, "name"))));

            if (Facts.Int(d, "minPasswordLength") == 0)
                yield return R.F("acc.minPwd0", Severity.Info,
                    "net accounts: Minimum password length 0.");
        }
    }
}
