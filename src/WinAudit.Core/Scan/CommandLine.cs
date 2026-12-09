using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    public sealed class CliArgs
    {
        public bool IsCli;
        public ScanOptions Options = new ScanOptions();
        public bool ShortReport = true;
        public bool DetailedReport = true;
        /// <summary>True when /report: was given (then a detailed report in Lite is an error, not silently dropped).</summary>
        public bool ReportGiven;
        public bool PrintMachineCode;
        public string OutDir;
        /// <summary>/lang:uk|en, or null to follow settings and Windows.</summary>
        public string Lang;
        public string Error;
    }

    /// <summary>WinAudit.exe /scan:all|quick|id,id /report:short,full /out:dir /updates:search | /machinecode</summary>
    public static class CommandLine
    {
        public const string Usage = "WinAudit.exe /scan:all|quick|<id>,<id> /report:short,full /out:<папка> [/updates:search] [/lang:uk|en] | /machinecode";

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
                        a.ShortReport = a.DetailedReport = false;
                        a.ReportGiven = true;
                        foreach (var r in Split(val))
                        {
                            if (r == "short" || r == "client") a.ShortReport = true;
                            else if (r == "full" || r == "tech") a.DetailedReport = true;
                            else { a.Error = "Невідомий тип звіту: " + r; return a; }
                        }
                        break;
                    case "machinecode":
                        a.PrintMachineCode = true;
                        break;
                    case "out":
                        a.OutDir = val.Trim().Trim('"');
                        break;
                    case "updates":
                        if (val.Trim().ToLowerInvariant() != "search") { a.Error = "Невідоме значення /updates: " + val; return a; }
                        a.Options.SearchPendingUpdates = true;
                        break;
                    case "lang":
                        var lang = val.Trim().ToLowerInvariant();
                        if (lang != LanguageChoice.Uk && lang != LanguageChoice.En) { a.Error = "Невідома мова /lang: " + val; return a; }
                        a.Lang = lang;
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
