using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    public sealed class SectionInfo
    {
        public readonly string Id;
        public readonly bool Quick;

        public SectionInfo(string id, bool quick)
        {
            Id = id; Quick = quick;
        }

        /// <summary>Title in Ukrainian; TitleIn gives another language.</summary>
        public string Title { get { return TitleIn(LanguageChoice.Uk); } }
        /// <summary>One or two lines for the tooltip: what the section checks (Ukrainian; DescriptionIn for another language).</summary>
        public string Description { get { return DescriptionIn(LanguageChoice.Uk); } }

        public string TitleIn(string lang) { return Texts.Get(lang, "section." + Id + ".title"); }
        public string DescriptionIn(string lang) { return Texts.Get(lang, "section." + Id + ".desc"); }
    }

    public static class SectionCatalog
    {
        public static readonly IReadOnlyList<SectionInfo> All = new List<SectionInfo>
        {
            new SectionInfo("license", true),
            new SectionInfo("protection", true),
            new SectionInfo("updates", true),
            new SectionInfo("firewall", true),
            new SectionInfo("network", true),
            new SectionInfo("accounts", true),
            new SectionInfo("system", true),
            new SectionInfo("autostart", true),
            new SectionInfo("software", false),
            new SectionInfo("browsers", false),
            new SectionInfo("policies", false),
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
