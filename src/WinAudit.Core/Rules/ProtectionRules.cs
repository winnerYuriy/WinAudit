using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class ProtectionRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "protection");
            if (d == null) yield break;

            var av = Facts.List(d, "avProducts");
            var enabled = av.Where(a => Facts.Bool(a, "enabled") == true).ToList();
            var defender = Facts.Obj(d, "defender");
            long sigAge = Facts.Int(defender, "signatureAgeDays") ?? 0;
            bool defenderOnly = enabled.Count > 0 && enabled.All(a => R.Has(Facts.Str(a, "name"), "Defender"));
            bool defenderStale = defenderOnly && defender != null && sigAge > 7;
            bool anyUpToDate = enabled.Any(a => Facts.Bool(a, "upToDate") == true);

            if (enabled.Count == 0)
                yield return R.FText("prot.av.none", Severity.Critical,
                    "Антивірус не працює",
                    "Комп'ютер не захищений від вірусів і програм-вимагачів.",
                    "Увімкнути Microsoft Defender або встановити інший антивірус.",
                    "No enabled antivirus registered in Security Center.", av);
            else if (!anyUpToDate || defenderStale)
                yield return R.FText("prot.av.outdated", Severity.Critical,
                    "Бази антивірусу застаріли",
                    "Антивірус не розпізнає нових вірусів.",
                    "Оновити бази антивірусу та перевірити, чому вони не оновлюються автоматично.",
                    defenderStale ? "Defender signatures are " + sigAge + " days old (> 7)." : "No enabled antivirus reports up-to-date signatures.",
                    enabled);
            else
            {
                var good = enabled.First(a => Facts.Bool(a, "upToDate") == true);
                yield return R.OkText("prot.ok", "Антивірус " + Facts.Str(good, "name") + " працює, бази актуальні",
                    "Enabled and up to date: " + string.Join(", ", enabled.Select(a => Facts.Str(a, "name"))), enabled);
            }

            var active = Facts.List(d, "threats").Where(t => Facts.Bool(t, "active") == true).ToList();
            if (active.Count > 0)
                yield return R.FText("prot.threats.active", Severity.Critical,
                    "Антивірус знайшов загрози, які ще не знешкоджені",
                    "Шкідлива програма може бути активною на комп'ютері.",
                    "Запустити повну перевірку антивірусом і видалити знайдені загрози.",
                    "Active threats: " + string.Join(", ", active.Select(t => Facts.Str(t, "name"))), active);

            var excl = new List<object>();
            foreach (var key in new[] { "paths", "processes", "extensions" })
                excl.AddRange(Facts.List(d, "exclusions." + key).Where(x => x is string && !((string)x).StartsWith("N/A", StringComparison.Ordinal)));
            if (excl.Count > 0)
                yield return R.FText("prot.exclusions", Severity.Warning,
                    "Частина файлів виключена з перевірки антивірусом",
                    "Віруси часто додають такі виключення, щоб антивірус їх не бачив.",
                    "Переглянути виключення і прибрати ті, що не потрібні.",
                    "Defender exclusions: " + string.Join("; ", excl.Cast<string>()), excl);
        }
    }
}
