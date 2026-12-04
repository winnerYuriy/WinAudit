using System;
using System.Collections.Generic;
using System.Linq;

namespace AuditCore
{
    public sealed class SectionInfo
    {
        public string Id;
        public string Title;
        public bool Quick;

        public SectionInfo(string id, string title, bool quick) { Id = id; Title = title; Quick = quick; }
    }

    public static class SectionCatalog
    {
        public static readonly IReadOnlyList<SectionInfo> All = new List<SectionInfo>
        {
            new SectionInfo("license", "Ліцензія та активатори", true),
            new SectionInfo("protection", "Захист і антивірус", true),
            new SectionInfo("updates", "Оновлення Windows", true),
            new SectionInfo("firewall", "Брандмауер", true),
            new SectionInfo("network", "Мережа та віддалений доступ", true),
            new SectionInfo("accounts", "Облікові записи", true),
            new SectionInfo("system", "Захист системи", true),
            new SectionInfo("autostart", "Автозапуск", true),
            new SectionInfo("software", "Програми", false),
            new SectionInfo("browsers", "Браузери", false),
            new SectionInfo("policies", "Політики реєстру", false),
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
