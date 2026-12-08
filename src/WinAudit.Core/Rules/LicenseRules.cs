using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class LicenseRules : IRule
    {
        private static readonly string[] ActivationExes = { "SppExtComObj.exe", "sppsvc.exe", "osppsvc.exe" };

        private const string PirateRisk = "Програми для «безкоштовної» активації працюють з повними правами системи і часто містять віруси, програми-шпигуни або дають зловмисникам доступ до комп'ютера.";

        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "license");
            if (d == null) yield break;
            bool domain = Facts.Bool(d, "partOfDomain") == true;

            foreach (var p in Facts.List(d, "products"))
            {
                var name = Facts.Str(p, "name");
                var friendly = R.FriendlyProduct(name);
                bool kms = Facts.Bool(p, "kmsClient") == true;
                long grace = Facts.Int(p, "graceDays") ?? 0;
                var host = (Facts.Str(p, "kmsHost") ?? "").Trim();
                var detail = name + ": channel=" + Facts.Str(p, "channel") + ", keyChannel=" + Facts.Str(p, "keyChannel") +
                             ", status=" + Facts.Str(p, "status") + ", graceDays=" + grace + ", kmsHost=" + (host.Length == 0 ? "<empty>" : host);

                if (kms && !domain)
                    yield return R.F("lic.kms.home", Severity.Critical,
                        friendly + " активовано піратським способом",
                        PirateRisk,
                        "Купити ліцензію або перейти на безкоштовну альтернативу, видалити сліди активатора і перевірити комп'ютер антивірусом.",
                        "KMS client activation on a non-domain PC. " + detail, new[] { p });
                if (kms && domain)
                    yield return R.F("lic.kms.domain", Severity.Info,
                        friendly + " активовано через корпоративний сервер ліцензій",
                        "Для комп'ютера в домені організації це нормально.",
                        "Переконатися, що сервер ліцензій належить організації.",
                        "KMS client on a domain-joined PC. " + detail, new[] { p });
                if (kms && grace > 400)
                    yield return R.F("lic.kms38", Severity.Critical,
                        friendly + ": ознака активатора з «вічною» активацією",
                        PirateRisk,
                        "Переактивувати систему легальним ключем, видалити сліди активатора і перевірити комп'ютер антивірусом.",
                        "KMS38-style grace period (" + grace + " days > 400). " + detail, new[] { p });
                if (host.StartsWith("127.", StringComparison.Ordinal) || host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                    yield return R.F("lic.kms.local", Severity.Critical,
                        friendly + ": на комп'ютері працює підроблений сервер активації",
                        PirateRisk,
                        "Видалити активатор, переактивувати легальним ключем і перевірити комп'ютер антивірусом.",
                        "KMS host points to the local machine. " + detail, new[] { p });
                if (!string.Equals(Facts.Str(p, "status"), "Licensed", StringComparison.OrdinalIgnoreCase))
                    yield return R.F("lic.notActivated", Severity.Warning,
                        friendly + " не активовано",
                        "Неактивована система нагадує про активацію, частина функцій може бути обмежена.",
                        "Активувати ліцензійним ключем.",
                        "Product status is not Licensed. " + detail, new[] { p });
                if (name != null && name.StartsWith("Windows", StringComparison.OrdinalIgnoreCase) && !kms &&
                    string.Equals(Facts.Str(p, "status"), "Licensed", StringComparison.OrdinalIgnoreCase))
                    yield return R.Ok("lic.ok", "Windows активована легально", detail, new[] { p });
            }

            var evidence = new List<object>();
            evidence.AddRange(Facts.List(d, "activatorFiles"));
            evidence.AddRange(Facts.List(d, "activatorTasks"));
            evidence.AddRange(Facts.List(d, "activatorServices"));
            evidence.AddRange(Facts.List(d, "defenderExclusions"));
            evidence.AddRange(Facts.List(d, "ifeoHooks").Where(h => ActivationExes.Any(e => string.Equals(e, Facts.Str(h, "exe"), StringComparison.OrdinalIgnoreCase))));
            if (evidence.Count > 0)
                yield return R.F("lic.activator", Severity.Critical,
                    "Знайдено сліди програми-активатора",
                    PirateRisk,
                    "Видалити активатор і всі його файли, перевірити комп'ютер антивірусом, активувати систему легально.",
                    "Activator artifacts: files/tasks/services/Defender exclusions/IFEO hooks on activation binaries (" + evidence.Count + " items).", evidence);

            var blocked = Facts.List(d, "hostsBlocked").Select(x => x as string).Where(x => x != null).ToList();
            if (blocked.Any(b => R.Has(b, "microsoft")))
                yield return R.F("lic.hosts.ms", Severity.Critical,
                    "Заблоковано сервери перевірки ліцензій Microsoft",
                    "Так роблять активатори, щоб приховати піратську активацію; заодно можуть не працювати оновлення.",
                    "Очистити файл hosts від цих записів і активувати систему легально.",
                    "hosts blocks " + blocked.Count + " license/activation host(s): " + string.Join(", ", blocked), blocked.Cast<object>());
            else if (blocked.Count > 0)
                yield return R.F("lic.hosts.other", Severity.Warning,
                    "Заблоковано сервери перевірки ліцензій програм",
                    "Це типова ознака зламаної програми; зламане ПЗ — поширене джерело вірусів.",
                    "Очистити файл hosts від цих записів, видалити зламану програму або купити ліцензію.",
                    "hosts blocks " + blocked.Count + " license/activation host(s): " + string.Join(", ", blocked), blocked.Cast<object>());

            var repacks = Facts.List(d, "repacks");
            if (repacks.Count > 0)
                yield return R.F("lic.repack", Severity.Warning,
                    "Встановлено неофіційні (зламані) збірки програм: " + repacks.Count,
                    "Зламані збірки завантажують з неперевірених сайтів; вони часто містять віруси або майнери.",
                    "Видалити або замінити офіційними версіями: " + R.Join(repacks.Select(r => Facts.Str(r, "name"))) + ".",
                    "Uninstall entries with RePack/crack publishers: " + string.Join("; ", repacks.Select(r => Facts.Str(r, "name") + " [" + Facts.Str(r, "publisher") + "]")), repacks);

            // Old versions that are mostly installed cracked: a hint for the technician only (Info is not in the client report).
            var old = Facts.List(d, "pirateProne");
            if (old.Count > 0)
                yield return R.F("lic.oldPirateProne", Severity.Info,
                    "Старі версії програм, які зараз зазвичай встановлюють зламаними: " + old.Count,
                    "Ці версії давно не продаються; найчастіше їх ставлять зламаними. Це лише підказка, а не доказ.",
                    "Перевірити, чи є на ці програми ліцензія; якщо ні — замінити офіційними або безкоштовними аналогами.",
                    "Old versions often installed cracked (verify the license): " + string.Join("; ", old.Select(r => Facts.Str(r, "name") + " " + Facts.Str(r, "version"))), old);
        }
    }
}
