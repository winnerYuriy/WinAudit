using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinAudit.Core;
using Xunit;

/// <summary>
/// Whole reports for the owner-pc fixture compared with files under Golden/. They pin every visible string,
/// so moving texts into the catalog cannot change a single Ukrainian word unnoticed.
/// Regenerate on purpose with WINAUDIT_UPDATE_GOLDEN=1.
/// </summary>
public class GoldenReportTests
{
    static readonly bool Update = Environment.GetEnvironmentVariable("WINAUDIT_UPDATE_GOLDEN") == "1";

    static string GoldenDir(string lang)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "WinAudit.Core.Tests.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "Golden", lang);
    }

    static ScanResult Scan(string lang)
    {
        var s = TestScan.Load("owner-pc.json");
        foreach (var sec in s.Sections) sec.Title = SectionCatalog.Find(sec.Section).TitleIn(lang); // as the app scans in that language
        Rules(s, lang);
        return s;
    }

    static void Rules(ScanResult s, string lang) => RulesEngine.Evaluate(s, new DateTime(2026, 12, 4), lang);

    static RemediationPack Guides(ScanResult s, string lang)
    {
        var first = s.Sections.SelectMany(x => x.Findings).First(f => f.Severity >= Severity.Warning);
        var key = new byte[32];
        var d = new Dictionary<string, string>
        {
            { lang + "/" + first.Id, lang == "en"
                ? "## Before you start\n\nMake a backup.\n\n## Steps\n\n1. Open **PowerShell** as administrator.\n2. Run:\n\n```powershell\nGet-Service | Select-Object -First 1\n```\n\n- `check` done"
                : "## Перш ніж почати\n\nЗбережіть копію.\n\n## Кроки\n\n1. Відкрийте **PowerShell** від імені адміністратора.\n2. Виконайте:\n\n```powershell\nGet-Service | Select-Object -First 1\n```\n\n- `перевірка` готово" },
        };
        return RemediationPack.Open(RemediationPack.Build(d, key), key);
    }

    static ReportContext Lite(string lang) => Ctx(lang, false, null);

    static ReportContext Ctx(string lang, bool pro, RemediationPack guides) => new ReportContext
    {
        Lang = lang,
        ClientName = lang == "en" ? "Smith" : "Іваненко",
        AppVersion = "0.1.0",
        Settings = new AppSettings(),
        IsPro = pro,
        LicensedTo = pro ? "Test User" : null,
        Guides = guides ?? RemediationPack.Empty,
    };

    static void Check(string lang, string file, string actual)
    {
        var path = Path.Combine(GoldenDir(lang), file);
        if (Update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, actual, new System.Text.UTF8Encoding(false));
            return;
        }
        Assert.True(File.Exists(path), "missing golden file " + path);
        var expected = File.ReadAllText(path);
        if (expected == actual) return;
        int i = 0;
        while (i < expected.Length && i < actual.Length && expected[i] == actual[i]) i++;
        int from = Math.Max(0, i - 80);
        Assert.Fail(file + " differs at " + i + ":\nexpected …" + expected.Substring(from, Math.Min(200, expected.Length - from))
                    + "\nactual   …" + actual.Substring(from, Math.Min(200, actual.Length - from)));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void ClientLite(string lang) => Check(lang, "client-lite.html", ClientReportBuilder.Build(Scan(lang), Lite(lang)));

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void ClientPro(string lang)
    {
        var s = Scan(lang);
        Check(lang, "client-pro.html", ClientReportBuilder.Build(s, Ctx(lang, true, Guides(s, lang))));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void TechPro(string lang)
    {
        var s = Scan(lang);
        Check(lang, "tech-pro.html", TechReportBuilder.Build(s, Ctx(lang, true, Guides(s, lang))));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void DataJson(string lang) => Check(lang, "data.json", Json.Serialize(Scan(lang), indented: true));
}
