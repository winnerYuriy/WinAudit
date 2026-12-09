using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

/// <summary>The report frame (headings, labels, footer, file names) in English.</summary>
public class EnglishReportTests
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");

    static ScanResult Scan()
    {
        var s = TestScan.Load("owner-pc.json");
        RulesEngine.Evaluate(s, new DateTime(2026, 12, 4));
        return s;
    }

    static ReportContext Ctx(bool pro) => new ReportContext
    {
        Lang = "en",
        AppVersion = "0.1.0",
        IsPro = pro,
        LicensedTo = pro ? "Test User" : null,
    };

    static string En(string key)
    {
        Assert.True(Texts.Has("en", key), "missing en key " + key);
        var t = Texts.Get("en", key);
        Assert.False(Cyrillic.IsMatch(t), key + ": " + t);
        return t;
    }

    [Fact]
    public void ClientReport_HasEnglishFrame()
    {
        var html = ClientReportBuilder.Build(Scan(), Ctx(false));
        Assert.Contains("<html lang=\"en\">", html);
        foreach (var key in new[] { "report.client.title", "report.attention", "report.ok", "report.risk", "report.action",
                                    "report.rating", "report.date", "report.computer", "report.pro.title" })
            Assert.Contains(Html.Encode(En(key)), html);
        Assert.Contains("4 Dec 2026 14:27", html);
        Assert.DoesNotContain("Що потребує уваги", html);
        Assert.DoesNotContain("Загальна оцінка", html);
    }

    [Fact]
    public void TechReport_HasEnglishFrame()
    {
        var html = TechReportBuilder.Build(Scan(), Ctx(true));
        Assert.Contains("<html lang=\"en\">", html);
        foreach (var key in new[] { "report.tech.title", "report.tech.summary", "report.tech.info", "report.license" })
            Assert.Contains(Html.Encode(En(key).Split('{')[0].Trim()), html);
        Assert.Contains("Test User", html);
        Assert.DoesNotContain("Зведення висновків", html);
        Assert.DoesNotContain("Технічна інформація", html);
    }

    [Fact]
    public void Summary_UsesEnglishPlurals()
    {
        var one = new List<Finding> { new Finding { Severity = Severity.Critical }, new Finding { Severity = Severity.Warning }, new Finding { Severity = Severity.Warning } };
        Assert.Equal("Found 1 critical problem and 2 warnings.", Html.Summary(one, "en"));
        Assert.Equal("No serious problems found.", Html.Summary(new List<Finding>(), "en"));
        Assert.Equal("Знайдено 1 критичну проблему і 2 попередження.", Html.Summary(one, "uk"));
    }

    [Fact]
    public void Rating_ShownInEnglish()
    {
        var html = ClientReportBuilder.Build(Scan(), Ctx(false));
        var rating = RulesEngine.OverallRating(Scan().Sections.SelectMany(s => s.Findings));
        Assert.Contains("rating-value\">" + Html.Encode(Html.RatingLabel(rating, "en")) + "<", html);
        Assert.False(Cyrillic.IsMatch(Html.RatingLabel(rating, "en")));
    }

    [Fact]
    public void AnonymizedMachine_IsPcStars()
    {
        var ctx = Ctx(false); ctx.AnonymizeMachine = true;
        Assert.Equal("PC-****", ctx.MachineLabel(Scan()));
        Assert.Equal("ПК-****", new ReportContext { AnonymizeMachine = true }.MachineLabel(Scan()));
    }

    [Fact]
    public void FileNames_PerLanguage()
    {
        Assert.Equal("Summary-report.html", ReportWriter.ClientFileName("en"));
        Assert.Equal("Detailed-report.html", ReportWriter.TechFileName("en"));
        Assert.Equal("Reports", ReportWriter.ReportsDirName("en"));
        Assert.Equal("Короткий-звіт.html", ReportWriter.ClientFileName("uk"));
        Assert.Equal("Детальний-звіт.html", ReportWriter.TechFileName("uk"));
        Assert.Equal("Звіти", ReportWriter.ReportsDirName("uk"));
    }

    [Fact]
    public void WriteAndDesktopCopy_UseEnglishNames()
    {
        var root = Path.Combine(Path.GetTempPath(), "wa-en-" + Guid.NewGuid().ToString("N"));
        try
        {
            var dir = ReportWriter.Write(new ReportBundle { ClientHtml = "c", TechHtml = "t" }, "PC_x", root, null, "en");
            Assert.Equal(Path.Combine(root, "Reports", "PC_x"), dir);
            Assert.True(File.Exists(Path.Combine(dir, "Summary-report.html")));
            Assert.True(File.Exists(Path.Combine(dir, "Detailed-report.html")));
            var copy = ReportWriter.CopyClientToDesktop(Path.Combine(dir, "Summary-report.html"), Path.Combine(root, "desk"), "PC_x", "en");
            Assert.Equal("Summary-report_PC_x.html", Path.GetFileName(copy));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void GuideMarkdown_CopyButtonInEnglish()
    {
        Assert.Contains(">Copy<", GuideMarkdown.ToHtml("```powershell\nx\n```", "en"));
        Assert.Contains(">Копіювати<", GuideMarkdown.ToHtml("```powershell\nx\n```"));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void CopyTexts_SafeInsideScriptQuotes(string lang)
    {
        foreach (var key in new[] { "report.copy", "report.copied" })
            Assert.DoesNotMatch("['\\\\<]", Texts.Get(lang, key));
    }

    // On Windows git checks .cs files out with CRLF; reports must not depend on that (the golden files are LF).
    [Fact]
    public void Css_HasNoCarriageReturns() => Assert.DoesNotContain("\r", Html.BaseCss);

    [Fact]
    public void ScanResult_LanguageWrittenOnlyWhenSet()
    {
        Assert.DoesNotContain("\"language\"", Json.Serialize(new ScanResult()));
        Assert.Contains("\"language\":\"en\"", Json.Serialize(new ScanResult { Language = "en" }).Replace(" ", ""));
    }

    [Fact]
    public void ScanErrors_InTheScanLanguage()
    {
        Assert.Equal(ScanOrchestrator.TimeoutError, Texts.Get("uk", "scan.timeout"));
        Assert.Equal(ScanOrchestrator.CancelledError, Texts.Get("uk", "scan.cancelled"));
        Assert.Equal("Timed out", En("scan.timeout"));
        Assert.Equal("Scan cancelled", En("scan.cancelled"));
    }
}
