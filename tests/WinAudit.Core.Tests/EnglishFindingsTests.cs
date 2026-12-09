using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

/// <summary>Findings, policies and whole reports in English. Every rule-test scenario is also checked in English (RuleScenarios).</summary>
public class EnglishFindingsTests
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");
    static readonly DateTime Now = new DateTime(2026, 12, 4);

    static ScanResult Owner(string lang)
    {
        var s = TestScan.Load("owner-pc.json");
        RulesEngine.Evaluate(s, Now, lang);
        return s;
    }

    static ReportContext Ctx(bool pro) => new ReportContext
    {
        Lang = "en",
        AppVersion = "0.1.0",
        Settings = new AppSettings(),
        IsPro = pro,
        LicensedTo = pro ? "Test User" : null,
    };

    /// <summary>The machine's own words in the fixture (computer name, program names, …): string values with Cyrillic.</summary>
    static List<string> MachineData()
    {
        var root = Json.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "owner-pc.json")));
        var found = new List<string>();
        void Walk(object o)
        {
            if (o is string s) { if (Cyrillic.IsMatch(s)) found.Add(s); }
            else if (o is Dictionary<string, object> d) foreach (var v in d.Values) Walk(v);
            else if (o is IEnumerable<object> l) foreach (var v in l) Walk(v);
        }
        Walk(root);
        return found.OrderByDescending(x => x.Length).ToList();
    }

    static void AssertEnglish(string what, string html)
    {
        foreach (var d in MachineData())
        {
            html = html.Replace(d, "").Replace(Html.Encode(d), "");
        }
        var m = Cyrillic.Match(html);
        Assert.False(m.Success, m.Success ? what + " has Cyrillic: …" + html.Substring(Math.Max(0, m.Index - 100), Math.Min(200, html.Length - Math.Max(0, m.Index - 100))) : "");
    }

    [Fact]
    public void OwnerPc_EveryFindingHasEnglishClientTexts()
    {
        var en = Owner("en").Sections.SelectMany(s => s.Findings).ToList();
        var uk = Owner("uk").Sections.SelectMany(s => s.Findings).ToList();
        Assert.Equal(uk.Select(f => f.Id), en.Select(f => f.Id));
        foreach (var f in en)
        {
            var problem = RuleScenarios.EnglishProblem(f);
            Assert.True(problem == null, problem);
        }
    }

    [Fact]
    public void RulesAndPolicies_HaveNoUkrainianInCode()
    {
        var src = Path.Combine(WinAudit.Core.Tests.RemediationFilesTests.RepoRoot(), "src", "WinAudit.Core");
        var files = Directory.GetFiles(Path.Combine(src, "Rules"), "*.cs").Concat(Directory.GetFiles(Path.Combine(src, "Policies"), "*.cs"));
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var code = lines[i].TrimStart();
                if (code.StartsWith("//")) continue;
                Assert.False(Cyrillic.IsMatch(code), Path.GetFileName(file) + ":" + (i + 1) + ": " + code);
            }
        }
    }

    [Fact]
    public void ShortReport_IsEnglishExceptMachineData()
    {
        AssertEnglish("short report", ClientReportBuilder.Build(Owner("en"), Ctx(false)));
    }

    [Fact]
    public void ProReports_AreEnglishExceptMachineData()
    {
        var s = Owner("en");
        AssertEnglish("Pro short report", ClientReportBuilder.Build(s, Ctx(true)));
        AssertEnglish("detailed report", TechReportBuilder.Build(s, Ctx(true)));
    }

    /// <summary>The real guide pack, both languages, as CI packs remediations/.</summary>
    static RemediationPack RealGuides()
    {
        var key = SecretBox.NewKey();
        var d = new Dictionary<string, string>();
        foreach (var lang in new[] { "uk", "en" })
            foreach (var f in WinAudit.Core.Tests.RemediationFilesTests.GuideFiles(lang))
                d[RemediationPack.Key(lang, Path.GetFileNameWithoutExtension(f))] = File.ReadAllText(f);
        return RemediationPack.Open(RemediationPack.Build(d, key), key);
    }

    [Fact]
    public void DetailedReport_WithTheRealGuides_IsEnglishAndHasAGuideForEveryProblem()
    {
        var s = Owner("en");
        var ctx = Ctx(true);
        ctx.Guides = RealGuides();
        var html = TechReportBuilder.Build(s, ctx);
        AssertEnglish("detailed report with guides", html);
        Assert.DoesNotContain(Html.Encode(Texts.Get("en", "report.tech.noguide")), html);
        Assert.Contains("<h4>Before you start</h4>", html);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"section\":\"system\"}")]
    public void BrokenCheckOutput_IsExplainedInTheReportLanguage(string output)
    {
        var en = SectionResult.FromCheckOutput(output, "System", 5, "en");
        Assert.False(en.Ok);
        Assert.False(Cyrillic.IsMatch(en.Error), en.Error);
        Assert.StartsWith("Некоректний JSON від перевірки: ", SectionResult.FromCheckOutput(output, "Система", 5).Error);
    }
}
