using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    /// <summary>Rules for the software, browsers and policies sections.</summary>
    internal sealed class SoftwareRules : IRule
    {
        private static readonly string[] OldOfficeYears = { "2021", "2019", "2016", "2013", "2010", "2007" };
        private static readonly string[] RiskyPermissions = { "<all_urls>", "webRequest", "cookies", "debugger", "*://*/*" };

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var sw = R.Data(scan, "software");
            if (sw != null)
            {
                var old = Facts.List(sw, "programs").Where(p => IsUnsupportedOffice(Facts.Str(p, "name"))).ToList();
                if (old.Count > 0)
                    yield return R.FText("sw.office.unsupported", Severity.Critical,
                        "Microsoft Office більше не отримує оновлень безпеки",
                        "Через документи Word і Excel часто поширюються віруси; без оновлень діри в Office не виправляються.",
                        "Перейти на Microsoft 365 або на безкоштовний офісний пакет (OnlyOffice, LibreOffice).",
                        "Unsupported Office: " + string.Join("; ", old.Select(p => Facts.Str(p, "name") + " " + Facts.Str(p, "version"))), old);
            }

            var pol = R.Data(scan, "policies");
            if (pol != null)
            {
                var forced = Facts.List(pol, "entries").Where(e => (Facts.Str(e, "key") ?? "").EndsWith("ExtensionInstallForcelist", StringComparison.OrdinalIgnoreCase)).ToList();
                if (forced.Count > 0)
                    yield return R.FText("br.forcedExtensions", Severity.Warning,
                        "У браузер примусово встановлено розширення",
                        "Користувач не може видалити таке розширення; так часто роблять рекламні й шпигунські програми.",
                        "Перевірити, хто встановив політику, і прибрати її, якщо це не адміністратор організації.",
                        "ExtensionInstallForcelist entries: " + string.Join("; ", forced.Select(e => Facts.Str(e, "value"))), forced);
            }

            var br = R.Data(scan, "browsers");
            if (br != null)
            {
                var risky = Facts.List(br, "chromium").Where(x => Facts.List(x, "permissions").OfType<string>()
                    .Any(p => RiskyPermissions.Any(r => string.Equals(r, p, StringComparison.OrdinalIgnoreCase)))).ToList();
                if (risky.Count > 0)
                    yield return R.FText("br.riskyExtensions", Severity.Info,
                        "Розширення браузера з широким доступом до сайтів: " + risky.Count,
                        "Такі розширення бачать усе, що ви відкриваєте в браузері, включно з паролями й банківськими сторінками.",
                        "Залишити лише потрібні розширення від відомих розробників.",
                        "Extensions with broad permissions: " + string.Join("; ", risky.Select(x => Facts.Str(x, "browser") + "/" + Facts.Str(x, "name"))), risky);
            }
        }

        private static bool IsUnsupportedOffice(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (!R.Has(name, "Microsoft Office") && !name.StartsWith("Office", StringComparison.OrdinalIgnoreCase)) return false;
            if (R.Has(name, "365")) return false;
            return OldOfficeYears.Any(y => name.Contains(y));
        }
    }
}
