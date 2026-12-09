using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class UpdatesRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "updates");
            if (d == null) yield break;
            long? au = Facts.Int(d, "auOptions");
            var startType = Facts.Str(d, "wuService.startType");
            bool disabled = au == 1 || string.Equals(startType, "Disabled", StringComparison.OrdinalIgnoreCase);
            bool notify = au == 2;

            if (disabled)
                yield return R.FText("upd.disabled", Severity.Critical,
                    "Автоматичні оновлення Windows вимкнені",
                    "Без оновлень у системі лишаються відомі діри, якими користуються віруси.",
                    "Увімкнути службу оновлень і автоматичне встановлення оновлень.",
                    "AUOptions=" + (au.HasValue ? au.ToString() : "<not set>") + ", wuauserv start=" + startType);
            if (notify)
                yield return R.FText("upd.notifyOnly", Severity.Warning,
                    "Оновлення Windows не встановлюються самі",
                    "Система лише повідомляє про оновлення; про них легко забути, і захист відстає.",
                    "Прибрати обмеження, щоб оновлення встановлювалися автоматично.",
                    "Policy AUOptions=2 (notify before download).");

            var last = Facts.Str(d, "lastSecurityUpdate");
            DateTime lastDate = DateTime.MinValue;
            bool known = last != null && DateTime.TryParseExact(last.Length >= 10 ? last.Substring(0, 10) : last, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out lastDate);
            bool stale = !known || (now.Date - lastDate.Date).TotalDays > 60;
            if (stale)
                yield return R.FText("upd.stale", Severity.Warning,
                    known ? "Оновлення безпеки не встановлювалися понад 2 місяці" : "Не вдалося знайти встановлених оновлень безпеки",
                    "Без свіжих оновлень у системі лишаються відомі діри.",
                    "Відкрити «Windows Update» і встановити всі оновлення; якщо виникає помилка — з'ясувати причину.",
                    known ? "Last security update installed " + last + " (" + (int)(now.Date - lastDate.Date).TotalDays + " days ago)." : "No security update date found.");

            var pendingNode = Facts.Get(d, "pending") as List<object>;
            if (pendingNode != null)
            {
                var nonDrivers = pendingNode.OfType<string>().Where(p => !IsDriver(p)).ToList();
                if (nonDrivers.Count > 0)
                    yield return R.FText("upd.pending", Severity.Warning,
                        "Є невстановлені оновлення Windows: " + nonDrivers.Count,
                        "Поки оновлення не встановлені, система вразлива.",
                        "Встановити оновлення через «Windows Update» і перезавантажити комп'ютер.",
                        "Pending (non-driver): " + string.Join("; ", nonDrivers), nonDrivers.Cast<object>());
            }

            if (Facts.Bool(d, "isWindows10") == true)
                yield return R.FText("upd.win10", Severity.Warning,
                    "Windows 10 більше не отримує безкоштовних оновлень безпеки",
                    "Підтримка Windows 10 закінчилася 14.10.2025; нові діри в системі вже не виправляються.",
                    "Перейти на Windows 11 або підключити платну програму розширених оновлень (ESU).",
                    Facts.Str(d, "osCaption") + " " + Facts.Str(d, "displayVersion") + " build " + Facts.Str(d, "build"));

            if (!disabled && !notify && !stale)
                yield return R.OkText("upd.ok", "Оновлення Windows встановлюються", "Last security update " + last + ", AUOptions not restrictive.");
        }

        /// <summary>Driver updates look like "Vendor - Class - date - version".</summary>
        private static bool IsDriver(string title)
        {
            var parts = title.Split(new[] { " - " }, StringSplitOptions.None);
            return parts.Length >= 4;
        }
    }
}
