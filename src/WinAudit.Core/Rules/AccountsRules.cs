using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core.Rules
{
    internal sealed class AccountsRules : IRule
    {
        public IEnumerable<Finding> Evaluate(ScanResult scan, DateTime now)
        {
            var d = R.Data(scan, "accounts");
            if (d == null) yield break;
            var uac = Facts.Obj(d, "uac");
            if (Facts.Int(d, "uac.enableLua") == 0)
                yield return R.FText("acc.uac.off", Severity.Critical,
                    "Контроль облікових записів (UAC) вимкнений",
                    "Будь-яка програма, зокрема вірус, отримує повні права без жодного запиту.",
                    "Увімкнути контроль облікових записів і перезавантажити комп'ютер.",
                    "EnableLUA=0", new object[] { uac });
            else if (Facts.Int(d, "uac.consentAdmin") == 0)
                yield return R.FText("acc.uac.silent", Severity.Warning,
                    "Контроль облікових записів не питає підтвердження",
                    "Програми отримують права адміністратора мовчки — так легше непомітно встановити вірус.",
                    "Повернути стандартний рівень контролю облікових записів.",
                    "ConsentPromptBehaviorAdmin=0", new object[] { uac });

            if (Facts.Bool(d, "plaintextPassword") == true)
                yield return R.FText("acc.plaintextPassword", Severity.Critical,
                    "Пароль користувача збережений у відкритому вигляді",
                    "Будь-яка програма може прочитати пароль від входу в систему.",
                    "Прибрати збережений пароль і змінити пароль облікового запису.",
                    "Winlogon DefaultPassword present.");
            if (Facts.Bool(d, "autoAdminLogon") == true)
                yield return R.FText("acc.autologon", Severity.Warning,
                    "Вхід у Windows відбувається автоматично, без пароля",
                    "Будь-хто, хто ввімкне комп'ютер, отримає доступ до всіх даних.",
                    "Вимкнути автоматичний вхід.",
                    "Winlogon AutoAdminLogon=1.");

            var noPwd = Facts.List(d, "users").Where(u => Facts.Bool(u, "enabled") == true && Facts.Bool(u, "isAdmin") == true && Facts.Bool(u, "passwordRequired") == false).ToList();
            if (noPwd.Count > 0)
                // PasswordRequired=False (UF_PASSWD_NOTREQD) is set on many healthy OOBE / Microsoft-account
                // admins, so it is not proof of an empty password: tech-only Info.
                yield return R.FText("acc.admin.noPassword", Severity.Info,
                    "Обліковий запис адміністратора може не мати пароля",
                    "Без пароля будь-хто з фізичним або мережевим доступом може увійти з повними правами.",
                    "Перевірити й встановити надійний пароль (або PIN Windows Hello) для облікових записів адміністраторів.",
                    "Enabled admin accounts with PasswordRequired=False (flag only, often set by Windows setup; verify manually): " + string.Join(", ", noPwd.Select(u => Facts.Str(u, "name"))), noPwd);

            if (Facts.Int(d, "minPasswordLength") == 0)
                yield return R.FText("acc.minPwd0", Severity.Info,
                    "Мінімальна довжина пароля не задана",
                    "Можна встановити дуже простий пароль.",
                    "Задати мінімальну довжину пароля 8+ символів.",
                    "net accounts: Minimum password length 0.");
        }
    }
}
