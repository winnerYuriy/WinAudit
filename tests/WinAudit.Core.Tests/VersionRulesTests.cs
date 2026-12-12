using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

public class VersionRulesTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 11);

    static VersionProgram Chrome() => new VersionProgram
    {
        Id = "chrome", Name = "Google Chrome", Match = "^Google Chrome$", Category = "browser",
        Latest = "143.0.7499.40", LatestSince = Now.AddDays(-31), OutdatedAfterDays = 30, OutdatedSeverity = Severity.Warning
    };

    static VersionProgram WinRar() => new VersionProgram
    {
        Id = "winrar", Name = "WinRAR", Match = "^WinRAR", Category = "archiver", Latest = "7.23", LatestSince = Now.AddDays(-40),
        MinSafe = "7.13", MinSafeCve = "CVE-2025-8088",
        MinSafeNote = new Dictionary<string, string> { { "uk", "Підміна шляху під час розпакування" }, { "en", "Path traversal when extracting" } }
    };

    static VersionProgram SevenZip() => new VersionProgram
    {
        Id = "7zip", Name = "7-Zip", Match = "^7-Zip", Category = "archiver", Latest = "26.06", LatestSince = Now.AddDays(-15), MinSafe = "24.09"
    };

    static VersionProgram Skype() => new VersionProgram
    {
        Id = "skype", Name = "Skype", Match = "^Skype", Category = "messenger", EndOfLife = new DateTime(2025, 5, 5)
    };

    static string P(string name, string version, string scope = "HKLM") =>
        "{\"name\":\"" + name + "\",\"version\":\"" + version + "\",\"publisher\":\"x\",\"installDate\":null,\"scope\":\"" + scope + "\"}";

    static ScanResult Scan(IEnumerable<VersionProgram> table, params string[] programs) => Scan(table, Now.AddDays(-1), programs);

    static ScanResult Scan(IEnumerable<VersionProgram> table, DateTime generated, params string[] programs)
    {
        var s = TestScan.Of("{\"section\":\"software\",\"data\":{\"programs\":[" + string.Join(",", programs) + "],\"msix\":[]}}");
        var t = new VersionTable { Generated = generated, Programs = table.ToList() };
        s.Versions = new VersionTableChoice { Table = t, Source = "embedded", Generated = generated };
        return s;
    }

    static List<Finding> Sw(ScanResult s, DateTime? now = null) =>
        RuleScenarios.Eval(s, now ?? Now).Where(f => f.Id.StartsWith("sw.")).ToList();

    [Fact]
    public void Evaluate_VulnerableWinRar()
    {
        var f = Assert.Single(Sw(Scan(new[] { WinRar() }, P("WinRAR 7.01 (64-bit)", "7.01.0"))));
        Assert.Equal("sw.vulnerable", f.Id);
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Contains("WinRAR 7.01.0", f.Client.Title);
        Assert.Contains("CVE-2025-8088", f.Tech.Detail);
    }

    [Fact]
    public void Evaluate_EndOfLifeSkype()
    {
        var f = Assert.Single(Sw(Scan(new[] { Skype() }, P("Skype version 8.150", "8.150"))));
        Assert.Equal("sw.endOfLife", f.Id);
        Assert.Equal(Severity.Warning, f.Severity);
    }

    [Fact]
    public void Evaluate_BrowserOutdatedAfter30Days()
    {
        var c = Chrome();
        c.LatestSince = Now.AddDays(-30);
        Assert.Empty(Sw(Scan(new[] { c }, P("Google Chrome", "142.0.7444.176"))));
        c.LatestSince = Now.AddDays(-31);
        var f = Assert.Single(Sw(Scan(new[] { c }, P("Google Chrome", "142.0.7444.176"))));
        Assert.Equal("sw.outdated.browser", f.Id);
        Assert.Equal(Severity.Warning, f.Severity);
    }

    [Fact]
    public void Evaluate_OtherOutdatedIsInfo()
    {
        var f = Assert.Single(Sw(Scan(new[] { SevenZip() }, P("7-Zip 26.05 (x64)", "26.05"))));
        Assert.Equal("sw.outdated", f.Id);
        Assert.Equal(Severity.Info, f.Severity);
    }

    [Fact]
    public void Evaluate_CurrentVersion_NoFinding()
    {
        Assert.Empty(Sw(Scan(new[] { SevenZip(), WinRar() }, P("7-Zip 26.06 (x64)", "26.06"), P("WinRAR 7.23 (64-bit)", "7.23.0"))));
    }

    [Fact]
    public void Evaluate_WorstFindingPerProgram()
    {
        var f = Sw(Scan(new[] { SevenZip() }, P("7-Zip 24.08", "24.08")));
        Assert.Equal("sw.vulnerable", Assert.Single(f).Id);
    }

    [Fact]
    public void Evaluate_DuplicateInstalls_WorstWins()
    {
        var s = Scan(new[] { Chrome() }, P("Google Chrome", "143.0.7499.40"), P("Google Chrome", "140.0.1", "HKU:S-1-5-21-1-2-3-1001"));
        var st = Assert.Single(SoftwareVersions.Evaluate(s, Now));
        Assert.Equal("outdated", st.Status);
        Assert.Equal("140.0.1", st.Installed);
        Assert.Equal("HKU:S-1-5-21-1-2-3-1001", st.Scope);
        Assert.Equal("sw.outdated.browser", Assert.Single(Sw(s)).Id);
    }

    [Fact]
    public void Evaluate_UnparsableVersion_NoFinding()
    {
        var s = Scan(new[] { SevenZip() }, P("7-Zip dev build", "dev"));
        Assert.Equal("unknown", Assert.Single(SoftwareVersions.Evaluate(s, Now)).Status);
        Assert.Empty(Sw(s));
    }

    [Fact]
    public void Evaluate_BadPattern_SkipsEntry()
    {
        var bad = new VersionProgram { Id = "bad", Name = "Bad", Match = "(", Latest = "1" };
        var evil = new VersionProgram { Id = "evil", Name = "Evil", Match = "^(a+)+$", Latest = "1" };
        var s = Scan(new[] { bad, evil, WinRar() }, P(new string('a', 40) + "!", "0.1"), P("WinRAR 6.00", "6.00"));
        Assert.Equal("sw.vulnerable", Assert.Single(Sw(s)).Id);
    }

    [Fact]
    public void Evaluate_PublisherMustMatchWhenGiven()
    {
        var c = Chrome();
        c.Publisher = "^Google";
        Assert.Empty(SoftwareVersions.Evaluate(Scan(new[] { c }, P("Google Chrome", "1.0")), Now));
    }

    [Fact]
    public void Evaluate_ClockBeforeLatestSince_NoOutdated()
    {
        var s = Scan(new[] { Chrome(), SevenZip() }, P("Google Chrome", "100.0"), P("7-Zip 26.05", "26.05"));
        Assert.Empty(Sw(s, new DateTime(2020, 1, 1)));
    }

    [Fact]
    public void Evaluate_StaleTable()
    {
        var stale = Assert.Single(Sw(Scan(new[] { SevenZip() }, Now.AddDays(-61), P("7-Zip 26.06", "26.06"))));
        Assert.Equal("sw.versions.stale", stale.Id);
        Assert.Equal(Severity.Info, stale.Severity);
        Assert.Contains(Now.AddDays(-61).ToString("dd.MM.yyyy"), stale.Client.Title);
        Assert.Empty(Sw(Scan(new[] { SevenZip() }, Now.AddDays(-60), P("7-Zip 26.06", "26.06"))));
    }

    [Fact]
    public void Evaluate_NoVersions_Silent()
    {
        var s = TestScan.Of("{\"section\":\"software\",\"data\":{\"programs\":[" + P("WinRAR 5.0", "5.0") + "],\"msix\":[]}}");
        Assert.Empty(Sw(s));
        Assert.Empty(SoftwareVersions.Evaluate(s, Now));
    }

    [Fact]
    public void Evaluate_VulnerableEnglishHasNoCyrillic()
    {
        var f = RulesEngine.Evaluate(Scan(new[] { WinRar() }, P("WinRAR 7.01", "7.01")), Now, "en").Single(x => x.Id == "sw.vulnerable");
        Assert.DoesNotMatch(new Regex("[Ѐ-ӿ]"), f.Client.Title + f.Client.Risk + f.Client.Action + f.Tech.Detail);
        Assert.Contains("Path traversal", f.Tech.Detail);
    }
}
