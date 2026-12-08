using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    public sealed class SectionInfo
    {
        public string Id;
        public string Title;
        public bool Quick;
        /// <summary>One or two lines for the tooltip: what the section checks.</summary>
        public string Description;

        public SectionInfo(string id, string title, bool quick, string description)
        {
            Id = id; Title = title; Quick = quick; Description = description;
        }
    }

    public static class SectionCatalog
    {
        public static readonly IReadOnlyList<SectionInfo> All = new List<SectionInfo>
        {
            new SectionInfo("license", "Ліцензія та активатори", true,
                "Активація Windows і Office, KMS-активація, сліди активаторів і зламаних програм, блокування серверів Microsoft у файлі hosts."),
            new SectionInfo("protection", "Захист і антивірус", true,
                "Антивірус і Microsoft Defender: чи увімкнений, чи свіжі бази, захист у реальному часі, винятки, знайдені загрози, SmartScreen."),
            new SectionInfo("updates", "Оновлення Windows", true,
                "Версія Windows і чи вона ще підтримується, дата останнього оновлення безпеки, стан служби Windows Update."),
            new SectionInfo("firewall", "Брандмауер", true,
                "Чи увімкнений брандмауер для всіх типів мереж, сторонні брандмауери, правила, що дозволяють вхідні підключення."),
            new SectionInfo("network", "Мережа та віддалений доступ", true,
                "Віддалений робочий стіл (RDP), застарілий SMB1, спільні папки, відкриті порти, DNS і проксі, програми віддаленого доступу (AnyDesk, TeamViewer тощо)."),
            new SectionInfo("accounts", "Облікові записи", true,
                "Облікові записи й адміністратори, налаштування UAC, автоматичний вхід, збережений пароль, мінімальна довжина пароля."),
            new SectionInfo("system", "Захист системи", true,
                "Secure Boot, TPM, шифрування диска BitLocker, захист ядра (VBS/HVCI), захист LSA, автозапуск з флешок."),
            new SectionInfo("autostart", "Автозапуск", true,
                "Програми в автозапуску, підозрілі завдання Планувальника, служби й запущені програми без цифрового підпису."),
            new SectionInfo("software", "Програми", false,
                "Список встановлених програм, застарілий Microsoft Office без оновлень безпеки."),
            new SectionInfo("browsers", "Браузери", false,
                "Розширення Chrome, Edge, Firefox та інших браузерів, їхні дозволи, примусово встановлені розширення."),
            new SectionInfo("policies", "Політики реєстру", false,
                "Політики Windows у реєстрі: чи не вимкнено ними антивірус, оновлення, брандмауер, чи не заблоковано Диспетчер завдань і редактор реєстру (ознака вірусу), які функції вимкнув «оптимізатор»."),
        }.AsReadOnly();

        public static IEnumerable<string> QuickIds { get { return All.Where(s => s.Quick).Select(s => s.Id); } }

        public static SectionInfo Find(string id)
        {
            return All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
        }

        /// <summary>Position in the catalog; unknown ids sort last.</summary>
        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return i;
            return int.MaxValue;
        }
    }
}
