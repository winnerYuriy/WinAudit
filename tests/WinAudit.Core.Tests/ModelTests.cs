using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class ModelTests
{
    [Fact]
    public void Catalog_HasElevenSectionsInSpecOrder() => Assert.Equal(
        new[] { "license", "protection", "updates", "firewall", "network", "accounts", "system", "autostart", "software", "browsers", "policies" },
        SectionCatalog.All.Select(s => s.Id));

    [Fact]
    public void Catalog_QuickExcludesSoftwareBrowsersPolicies() => Assert.Equal(
        new[] { "license", "protection", "updates", "firewall", "network", "accounts", "system", "autostart" }, SectionCatalog.QuickIds);

    [Fact]
    public void Catalog_UkrainianTitles()
    {
        Assert.Equal(
            new[] { "Ліцензія та активатори", "Захист і антивірус", "Оновлення Windows", "Брандмауер", "Мережа та віддалений доступ",
                    "Облікові записи", "Захист системи", "Автозапуск", "Програми", "Браузери", "Політики реєстру" },
            SectionCatalog.All.Select(s => s.Title));
    }

    [Fact]
    public void Catalog_FindById() => Assert.Equal("Брандмауер", SectionCatalog.Find("firewall").Title);

    [Theory]
    [InlineData(null, false)]
    [InlineData(6, false)]
    [InlineData(10, true)]
    [InlineData(11, true)]
    public void OsGuard_SupportsOnlyWin10AndLater(int? major, bool ok) => Assert.Equal(ok, OsGuard.IsSupported(major));

    [Fact]
    public void OsGuard_Message() =>
        Assert.Equal("Ця версія Windows не підтримується і більше не отримує оновлень безпеки.", OsGuard.UnsupportedMessage);

    [Fact]
    public void Facts_DottedPathAndMissing()
    {
        var d = Json.Parse("{\"rdp\":{\"enabled\":true,\"port\":3389},\"name\":\"x\",\"list\":[1,2]}");
        Assert.True(Facts.Bool(d, "rdp.enabled"));
        Assert.Equal(3389, Facts.Int(d, "rdp.port"));
        Assert.Null(Facts.Bool(d, "rdp.nla"));
        Assert.Empty(Facts.List(d, "x.y"));
        Assert.Equal("x", Facts.Str(d, "name"));
        Assert.Equal(2, Facts.List(d, "list").Count);
        Assert.NotNull(Facts.Obj(d, "rdp"));
        Assert.Null(Facts.Obj(d, "name"));
        Assert.Null(Facts.Int(d, "name"));
        Assert.Null(Facts.Str(null, "a"));
    }

    [Fact]
    public void Facts_IntAcceptsWholeDouble() => Assert.Equal(5, Facts.Int(Json.Parse("{\"a\":5.0}"), "a"));

    [Fact]
    public void SectionResult_FromCheckOutput_Valid()
    {
        var r = SectionResult.FromCheckOutput("{\"section\":\"network\",\"data\":{\"a\":1}}", "Мережа", 12);
        Assert.True(r.Ok);
        Assert.Equal("network", r.Section);
        Assert.Equal("Мережа", r.Title);
        Assert.Equal(12, r.DurationMs);
        Assert.Equal(1L, r.Data["a"]);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void SectionResult_FromCheckOutput_InvalidJson_IsFailed()
    {
        var r = SectionResult.FromCheckOutput("not json", "Мережа", 5);
        Assert.False(r.Ok);
        Assert.Contains("JSON", r.Error);
    }

    [Fact]
    public void SectionResult_FromCheckOutput_MissingData_IsFailed()
    {
        var r = SectionResult.FromCheckOutput("{\"section\":\"network\"}", "Мережа", 5);
        Assert.False(r.Ok);
    }

    [Fact]
    public void SectionResult_Failed()
    {
        var r = SectionResult.Failed("updates", "Оновлення Windows", "Перевищено час очікування", 60000);
        Assert.False(r.Ok);
        Assert.Equal("Перевищено час очікування", r.Error);
        Assert.NotNull(r.Data);
    }

    [Fact]
    public void ScanResult_SerializesFindingsWithSeverityAsLowercaseString()
    {
        var json = Json.Serialize(SampleScanWithOneCriticalFinding());
        Assert.Contains("\"severity\":\"critical\"", json);
        Assert.Contains("\"durationMs\":7", json);
        Assert.Contains("\"machineName\":\"PC1\"", json);
        Assert.Contains("\"startedAt\":\"2026-12-04T15:30:00\"", json);
        Assert.Contains("\"client\":{\"title\":\"T\",\"risk\":\"R\",\"action\":\"A\"}", json);
        Assert.Contains("\"tech\":{\"detail\":\"D\",\"evidence\":[1]}", json);
    }

    [Fact]
    public void ScanResult_Get()
    {
        var s = SampleScanWithOneCriticalFinding();
        Assert.Same(s.Sections[0], s.Get("license"));
        Assert.Null(s.Get("nope"));
    }

    internal static ScanResult SampleScanWithOneCriticalFinding()
    {
        var sec = SectionResult.FromCheckOutput("{\"section\":\"license\",\"data\":{}}", "Ліцензія та активатори", 7);
        sec.Findings.Add(new Finding
        {
            Id = "lic.kms.home",
            Section = "license",
            Severity = Severity.Critical,
            Client = new ClientText { Title = "T", Risk = "R", Action = "A" },
            Tech = new TechInfo { Detail = "D", Evidence = new List<object> { 1 } }
        });
        return new ScanResult { MachineName = "PC1", StartedAt = new DateTime(2026, 12, 4, 15, 30, 0), AppVersion = "0.1.0", Sections = { sec } };
    }
}
