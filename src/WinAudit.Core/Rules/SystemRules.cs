using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class SystemRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "system");
            if (d == null) yield break;

            if (Facts.Bool(d, "secureBoot") == false)
                yield return R.FText("sys.secureBoot.off", Severity.Warning,
                    "Безпечне завантаження (Secure Boot) вимкнене",
                    "Шкідливі програми можуть запускатися ще до старту Windows і антивірусу.",
                    "Увімкнути Secure Boot у налаштуваннях UEFI (BIOS).",
                    "Confirm-SecureBootUEFI = False");

            var sysDrive = Facts.Str(d, "systemDrive") ?? "C:";
            var bl = Facts.List(d, "bitlocker").Where(b => string.Equals(Facts.Str(b, "mount"), sysDrive, StringComparison.OrdinalIgnoreCase) &&
                                                         !string.Equals(Facts.Str(b, "protection"), "On", StringComparison.OrdinalIgnoreCase)).ToList();
            if (bl.Count > 0)
                yield return R.FText("sys.bitlocker.off", Severity.Warning,
                    "Системний диск не зашифрований",
                    "Якщо ноутбук або диск вкрадуть, усі файли можна буде прочитати.",
                    "Увімкнути шифрування диска (BitLocker або «Шифрування пристрою») і зберегти ключ відновлення.",
                    "BitLocker on " + sysDrive + ": protection=" + Facts.Str(bl[0], "protection") + ", status=" + Facts.Str(bl[0], "status"), bl);

            if (Facts.Bool(d, "hvci") == true && Facts.Bool(d, "vbsRunning") == true)
                yield return R.OkText("sys.hvci.ok", "Увімкнено захист пам'яті (цілісність пам'яті)", "VBS running, HVCI enabled.");

            if (Facts.Bool(d, "wshEnabled") == true)
                yield return R.FText("sys.wsh", Severity.Info,
                    "Увімкнено виконання застарілих скриптів Windows",
                    "Через такі скрипти часто приходять віруси у вкладеннях листів.",
                    "Вимкнути Windows Script Host, якщо він не потрібен.",
                    "Windows Script Host Enabled != 0.");
        }
    }
}
