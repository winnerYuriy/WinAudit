using System;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class VersionReportTests
{
    static readonly DateTime Generated = new DateTime(2026, 12, 11, 3, 17, 0, DateTimeKind.Utc);

    static ScanResult Scan(string source)
    {
        var s = TestScan.Of("{\"section\":\"software\",\"data\":{\"programs\":[{\"name\":\"7-Zip 24.08 (x64)\",\"version\":\"24.08\",\"publisher\":\"Igor Pavlov\",\"installDate\":null,\"scope\":\"HKLM\"}],\"msix\":[]}}");
        var p = new VersionProgram { Id = "7zip", Name = "7-Zip", Match = "^7-Zip", Latest = "26.06", LatestSince = new DateTime(2026, 11, 1), MinSafe = "24.09" };
        s.Versions = new VersionTableChoice { Table = new VersionTable { Generated = Generated, Programs = { p } }, Source = source, Generated = Generated };
        RulesEngine.Evaluate(s, new DateTime(2026, 12, 11));
        return s;
    }

    static ReportContext Ctx(string lang = "uk") => new ReportContext { AppVersion = "0.4.0", Lang = lang, IsPro = true };

    [Fact]
    public void Client_ShowsOnlineSourceAndDate() =>
        Assert.Contains("Таблиця версій програм від 11.12.2026 (онлайн)", ClientReportBuilder.Build(Scan("online"), Ctx()));

    [Fact]
    public void Client_English_ShowsEmbedded() =>
        Assert.Contains("(built into the program)", ClientReportBuilder.Build(Scan("embedded"), Ctx("en")));

    [Fact]
    public void Client_NoTable_SaysNotChecked()
    {
        var s = Scan("embedded");
        s.Versions = new VersionTableChoice { Source = "none", Reason = "notConfigured" };
        Assert.Contains("версії програм не перевірялись", ClientReportBuilder.Build(s, Ctx()));
    }

    [Theory]
    [InlineData("uk", "network", "язку із сайтом.")]
    [InlineData("uk", "older", "старіша за вбудовану")]
    [InlineData("en", "signature", "signature did not match")]
    public void Client_EmbeddedAfterOnlineFailure_SaysWhy(string lang, string reason, string text)
    {
        var s = Scan("embedded");
        s.Versions.Reason = reason;
        Assert.Contains(text, ClientReportBuilder.Build(s, Ctx(lang)));
    }

    [Fact]
    public void Client_NoVersions_NoLine()
    {
        var s = Scan("online");
        s.Versions = null;
        Assert.DoesNotContain("Таблиця версій", ClientReportBuilder.Build(s, Ctx()));
    }

    [Fact]
    public void Tech_ListsRecognizedPrograms()
    {
        var html = TechReportBuilder.Build(Scan("online"), Ctx());
        Assert.Contains("<h3>Версії програм</h3>", html);
        Assert.Contains("<td>7-Zip</td><td>24.08</td><td>26.06</td><td>24.09</td><td>вразлива</td>", html);
        Assert.Contains("Таблиця версій програм від 11.12.2026 (онлайн)", html);
    }
}
