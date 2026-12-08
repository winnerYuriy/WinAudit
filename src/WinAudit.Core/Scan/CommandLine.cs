using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    public sealed class CliArgs
    {
        public bool IsCli;
        public ScanOptions Options = new ScanOptions();
        public bool ClientReport = true;
        public bool TechReport = true;
        public string OutDir;
        public string Error;
    }

    /// <summary>WinAudit.exe /scan:all|quick|id,id /report:client,tech /out:dir /updates:search</summary>
    public static class CommandLine
    {
        public const string Usage = "WinAudit.exe /scan:all|quick|<id>,<id> /report:client,tech /out:<папка> [/updates:search]";

        public static CliArgs Parse(string[] args)
        {
            var a = new CliArgs();
            if (args == null || args.Length == 0) return a;
            a.IsCli = true;
            bool scanGiven = false;
            foreach (var raw in args)
            {
                var arg = raw ?? "";
                var colon = arg.IndexOf(':');
                var key = (colon > 0 ? arg.Substring(0, colon) : arg).TrimStart('/', '-').ToLowerInvariant();
                var val = colon > 0 ? arg.Substring(colon + 1) : "";
                switch (key)
                {
                    case "scan":
                        scanGiven = true;
                        var ids = Split(val);
                        if (ids.Count == 1 && ids[0] == "all") a.Options.Sections.UnionWith(SectionCatalog.All.Select(s => s.Id));
                        else if (ids.Count == 1 && ids[0] == "quick") a.Options.Sections.UnionWith(SectionCatalog.QuickIds);
                        else
                            foreach (var id in ids)
                            {
                                if (SectionCatalog.Find(id) == null) { a.Error = "Невідомий розділ: " + id; return a; }
                                a.Options.Sections.Add(id);
                            }
                        if (a.Options.Sections.Count == 0) { a.Error = "Не вказано жодного розділу"; return a; }
                        break;
                    case "report":
                        a.ClientReport = a.TechReport = false;
                        foreach (var r in Split(val))
                        {
                            if (r == "client") a.ClientReport = true;
                            else if (r == "tech") a.TechReport = true;
                            else { a.Error = "Невідомий тип звіту: " + r; return a; }
                        }
                        break;
                    case "out":
                        a.OutDir = val.Trim().Trim('"');
                        break;
                    case "updates":
                        if (val.Trim().ToLowerInvariant() != "search") { a.Error = "Невідоме значення /updates: " + val; return a; }
                        a.Options.SearchPendingUpdates = true;
                        break;
                    default:
                        a.Error = "Невідомий параметр: " + arg;
                        return a;
                }
            }
            if (!scanGiven) a.Options.Sections.UnionWith(SectionCatalog.All.Select(s => s.Id));
            return a;
        }

        private static List<string> Split(string v)
        {
            return (v ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).ToList();
        }
    }
}
