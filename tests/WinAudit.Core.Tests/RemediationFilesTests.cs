using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace WinAudit.Core.Tests;

/// <summary>Checks the plain-text guide sources in remediations/uk and remediations/en (they are packed into the exe by CI).</summary>
public class RemediationFilesTests
{
    public static readonly string[] Headings =
    {
        "## Що це означає",
        "## Перед початком",
        "## Кроки у вікнах Windows",
        "## Команди PowerShell",
        "## Як перевірити",
        "## Якщо щось пішло не так",
    };

    public static readonly string[] EnHeadings =
    {
        "## What this means",
        "## Before you start",
        "## Steps in Windows",
        "## PowerShell commands",
        "## How to check",
        "## If something goes wrong",
    };

    internal static string[] HeadingsIn(string lang) => lang == "en" ? EnHeadings : Headings;

    internal static string BeforeStarting(string lang) => HeadingsIn(lang)[1];

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "WinAudit.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    internal static string GuidesRoot() => Path.Combine(RepoRoot(), "remediations");

    internal static string GuidesDir(string lang = "uk") => Path.Combine(GuidesRoot(), lang);

    /// <summary>The guides of one language; none while that language's folder does not exist yet.</summary>
    internal static IEnumerable<string> GuideFiles(string lang = "uk") =>
        Directory.Exists(GuidesDir(lang))
            ? Directory.GetFiles(GuidesDir(lang), "*.md").Where(f => !string.Equals(Path.GetFileName(f), "README.md", StringComparison.OrdinalIgnoreCase))
            : Enumerable.Empty<string>();

    internal static string GuidePath(string lang, string id) => Path.Combine(GuidesDir(lang), id + ".md");

    /// <summary>Finding ids the rules can produce, read from the rule sources so the list never goes stale.</summary>
    internal static HashSet<string> KnownIds()
    {
        var src = Path.Combine(RepoRoot(), "src", "WinAudit.Core");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(Path.Combine(src, "Rules"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F(?:K|Text)?\\(\"([^\"]+)\""))
                ids.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs")), "Id = \"([^\"]+)\""))
            ids.Add(m.Groups[1].Value);
        return ids;
    }

    /// <summary>Finding ids that can be reported as Critical, read from the rule sources.</summary>
    internal static HashSet<string> CriticalIds()
    {
        var src = Path.Combine(RepoRoot(), "src", "WinAudit.Core");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(Path.Combine(src, "Rules"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F(?:K|Text)?\\(\"([^\"]+)\",[^\\n]*?Severity\\.Critical"))
                ids.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs")), "Id = \"([^\"]+)\", Severity = Severity\\.Critical"))
            ids.Add(m.Groups[1].Value);
        return ids;
    }

    public static readonly string[] PlannedCriticalIds =
    {
        "acc.plaintextPassword", "acc.uac.off", "auto.disguisedTask", "lic.activator", "lic.hosts.ms", "lic.kms.home",
        "lic.kms.local", "lic.kms38", "net.rdp.noNla", "net.smb1", "prot.av.none", "prot.av.outdated",
        "prot.threats.active", "sw.office.unsupported", "upd.disabled", "pol.tools.blocked", "pol.installer.elevated",
        "net.db.exposed",
    };

    [Fact]
    public void CriticalIdsAreReadFromRuleSources()
    {
        Assert.Equal(PlannedCriticalIds.OrderBy(x => x), CriticalIds().OrderBy(x => x));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void AllCriticalFindingsHaveGuides(string lang)
    {
        var missing = CriticalIds().Where(id => !File.Exists(GuidePath(lang, id))).OrderBy(x => x).ToList();
        Assert.True(missing.Count == 0, lang + ": no guide for: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void AllWarningFindingsHaveGuides(string lang)
    {
        var missing = WarningIds().Where(id => !File.Exists(GuidePath(lang, id))).OrderBy(x => x).ToList();
        Assert.True(missing.Count == 0, lang + ": no guide for: " + string.Join(", ", missing));
    }

    [Fact]
    public void GuidesFolderHasAtLeastOneGuide()
    {
        Assert.True(Directory.Exists(GuidesDir("uk")), "remediations/uk/ folder is missing");
        Assert.NotEmpty(GuideFiles("uk"));
        Assert.True(File.Exists(Path.Combine(GuidesRoot(), "README.md")));
        Assert.Empty(Directory.GetFiles(GuidesRoot(), "*.md").Where(f => Path.GetFileName(f) != "README.md"));
    }

    [Fact]
    public void KnownIdsAreReadFromRuleSources()
    {
        var ids = KnownIds();
        Assert.Contains("net.db.exposed", ids);
        Assert.Contains("pol.tools.blocked", ids);
        Assert.Contains("acc.uac.off", ids);
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void EveryGuideIsNamedAfterAKnownFinding(string lang)
    {
        var ids = KnownIds();
        var unknown = GuideFiles(lang).Select(Path.GetFileNameWithoutExtension).Where(n => !ids.Contains(n!)).ToList();
        Assert.True(unknown.Count == 0, "unknown finding ids: " + string.Join(", ", unknown));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void EveryGuideHasAllSixHeadingsInOrder(string lang)
    {
        var headings = HeadingsIn(lang);
        foreach (var f in GuideFiles(lang))
        {
            var lines = File.ReadAllLines(f).Select(l => l.TrimEnd()).ToList();
            var positions = headings.Select(h => lines.IndexOf(h)).ToList();
            for (int i = 0; i < headings.Length; i++)
                Assert.True(positions[i] >= 0, Path.GetFileName(f) + ": missing '" + headings[i] + "'");
            Assert.True(positions.SequenceEqual(positions.OrderBy(p => p)), Path.GetFileName(f) + ": headings out of order");
        }
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void EveryGuidePacksAndRendersWithCommands(string lang)
    {
        var key = SecretBox.NewKey();
        var guides = GuideFiles(lang).ToDictionary(f => lang + "/" + Path.GetFileNameWithoutExtension(f)!, File.ReadAllText);
        var pack = RemediationPack.Open(RemediationPack.Build(guides, key), key);
        foreach (var k in guides.Keys)
        {
            var html = GuideMarkdown.ToHtml(pack.Get(lang, k.Substring(3)), lang);
            Assert.Contains("class=\"cmd\"", html);
        }
    }

    // ----- Warning findings (stage 4) and guide safety guards -----

    /// <summary>Finding ids that can be reported as Warning and are not Critical elsewhere, read from the rule sources.</summary>
    internal static HashSet<string> WarningIds()
    {
        var src = Path.Combine(RepoRoot(), "src", "WinAudit.Core");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(Path.Combine(src, "Rules"), "*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F(?:K|Text)?\\(\"([^\"]+)\",[^\\n]*?Severity\\.Warning"))
                ids.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs")), "Id = \"([^\"]+)\", Severity = Severity\\.Warning"))
            ids.Add(m.Groups[1].Value);
        ids.ExceptWith(CriticalIds());
        return ids;
    }

    public static readonly string[] PlannedWarningIds =
    {
        "acc.autologon", "acc.uac.silent", "sys.bitlocker.off", "sys.secureBoot.off",
        "fw.off", "fw.inbound.allow", "net.rdp.enabled", "net.remoteTool", "net.share.everyone", "prot.av.notRegistered", "prot.exclusions", "prot.realtime.off",
        "upd.notifyOnly", "upd.pending", "upd.stale", "upd.win10",
        "lic.hosts.other", "lic.notActivated", "lic.repack", "auto.suspiciousTasks", "auto.unsigned", "br.forcedExtensions",
        "pol.defender.off", "pol.firewall.off", "pol.remote.weak", "pol.restore.off", "pol.smartscreen.off",
        "pol.updates.off", "pol.updates.wsus", "pol.user.restricted",
        "sw.vulnerable", "sw.endOfLife", "sw.outdated.browser",
    };

    /// <summary>id → phrase that must appear (any case) in the guide's "Перед початком" section.</summary>
    public static readonly Dictionary<string, string> RequiredBeforeStarting = new Dictionary<string, string>
    {
        { "acc.autologon", "пароль" },
        { "sys.bitlocker.off", "ключ відновлення" },
        { "sys.secureBoot.off", "MBR" },
        { "fw.off", "інші комп'ютери" },
        { "fw.inbound.allow", "інші комп'ютери" },
        { "prot.realtime.off", "сторонній антивірус" },
        { "net.rdp.enabled", "віддалено" },
        { "net.remoteTool", "віддалено" },
        { "net.share.everyone", "інші комп'ютери" },
        { "prot.exclusions", "бази даних" },
        { "upd.notifyOnly", "адміністратор" },
        { "upd.pending", "перезавантаж" },
        { "upd.win10", "резервн" },
        { "lic.hosts.other", "перестати працювати" },
        { "lic.repack", "збереж" },
        { "auto.suspiciousTasks", "вимкніть" },
        { "br.forcedExtensions", "адміністратор" },
        { "pol.firewall.off", "інші комп'ютери" },
        { "pol.remote.weak", "резервного копіювання" },
        { "pol.updates.wsus", "домен" },
    };

    internal static string Section(string guideText, string heading)
    {
        var lines = guideText.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, l => l.TrimEnd() == heading);
        if (start < 0) return "";
        var end = Array.FindIndex(lines, start + 1, l => l.StartsWith("## "));
        return string.Join("\n", lines.Skip(start + 1).Take((end < 0 ? lines.Length : end) - start - 1));
    }

    [Fact]
    public void WarningIdsAreReadFromRuleSources() =>
        Assert.Equal(PlannedWarningIds.OrderBy(x => x), WarningIds().OrderBy(x => x));

    [Theory]
    [InlineData("net.db.exposed")]
    [InlineData("acc.autologon")]
    [InlineData("acc.uac.silent")]
    [InlineData("sys.bitlocker.off")]
    [InlineData("sys.secureBoot.off")]
    [InlineData("fw.off")]
    [InlineData("fw.inbound.allow")]
    [InlineData("prot.realtime.off")]
    [InlineData("net.rdp.enabled")]
    [InlineData("net.remoteTool")]
    [InlineData("net.share.everyone")]
    [InlineData("prot.exclusions")]
    [InlineData("upd.notifyOnly")]
    [InlineData("upd.pending")]
    [InlineData("upd.stale")]
    [InlineData("upd.win10")]
    [InlineData("lic.hosts.other")]
    [InlineData("lic.notActivated")]
    [InlineData("lic.repack")]
    [InlineData("auto.suspiciousTasks")]
    [InlineData("auto.unsigned")]
    [InlineData("br.forcedExtensions")]
    [InlineData("pol.defender.off")]
    [InlineData("pol.firewall.off")]
    [InlineData("pol.remote.weak")]
    [InlineData("pol.restore.off")]
    [InlineData("pol.smartscreen.off")]
    [InlineData("pol.updates.off")]
    [InlineData("pol.updates.wsus")]
    [InlineData("pol.user.restricted")]
    [InlineData("sw.vulnerable")]
    [InlineData("sw.endOfLife")]
    [InlineData("sw.outdated.browser")]
    public void GuideExists(string id) =>
        Assert.True(File.Exists(GuidePath("uk", id)), "no guide for " + id);

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void NoGuideUsesNestedLists(string lang)
    {
        var nested = new Regex(@"^[ \t]+(-|\d+\.)\s", RegexOptions.Multiline);
        foreach (var f in GuideFiles(lang)) Assert.False(nested.IsMatch(File.ReadAllText(f)), Path.GetFileName(f) + ": nested list");
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void NoGuideDownloadsOrRunsRemoteCode(string lang)
    {
        var bad = new Regex(@"(?i)\b(Invoke-WebRequest|iwr|Invoke-RestMethod|irm|Invoke-Expression|iex|curl|wget|Start-BitsTransfer|DownloadString|DownloadFile|Install-Module|PSWindowsUpdate)\b");
        foreach (var f in GuideFiles(lang))
        {
            var m = bad.Match(File.ReadAllText(f));
            Assert.False(m.Success, Path.GetFileName(f) + ": " + m.Value);
        }
    }

    /// <summary>A guide names another finding by its exact title: «…» after «знахідка» in Ukrainian, “…” after “finding” in English.</summary>
    [Theory]
    [InlineData("uk", "знахід\\w*\\s+«([^»]+)»")]
    [InlineData("en", "finding\\w*\\s+“([^”]+)”")]
    public void GuideCrossReferencesNameRealFindings(string lang, string reference)
    {
        var text = string.Concat(Texts.Keys(lang).Select(k => Texts.Raw(lang, k) + "\n"));
        foreach (var f in GuideFiles(lang))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), reference))
                foreach (var part in m.Groups[1].Value.Split('…').Select(p => p.Trim(' ', '.')).Where(p => p.Length > 0))
                    Assert.True(text.Contains(part), lang + "/" + Path.GetFileName(f) + ": no finding titled «" + m.Groups[1].Value + "»");
    }

    [Theory]
    [InlineData("uk", "адміністратор")]
    [InlineData("en", "administrator")]
    public void PolicyGuidesSendOrganisationsToTheirAdmin(string lang, string admin)
    {
        foreach (var f in GuideFiles(lang).Where(f => Path.GetFileName(f).StartsWith("pol.", StringComparison.Ordinal)))
            Assert.Contains(admin, Section(File.ReadAllText(f), BeforeStarting(lang)), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The same warnings as RequiredBeforeStarting, in the English guides.</summary>
    public static readonly Dictionary<string, string> RequiredBeforeStartingEn = new Dictionary<string, string>
    {
        { "acc.autologon", "password" },
        { "sys.bitlocker.off", "recovery key" },
        { "sys.secureBoot.off", "MBR" },
        { "fw.off", "other computers" },
        { "fw.inbound.allow", "other computers" },
        { "prot.realtime.off", "third-party antivirus" },
        { "net.rdp.enabled", "remotely" },
        { "net.remoteTool", "remotely" },
        { "net.share.everyone", "other computers" },
        { "prot.exclusions", "database" },
        { "upd.notifyOnly", "administrator" },
        { "upd.pending", "restart" },
        { "upd.win10", "backup" },
        { "lic.hosts.other", "stop working" },
        { "lic.repack", "save" },
        { "auto.suspiciousTasks", "disable" },
        { "br.forcedExtensions", "administrator" },
        { "pol.firewall.off", "other computers" },
        { "pol.remote.weak", "backup" },
        { "pol.updates.wsus", "domain" },
    };

    [Fact]
    public void RequiredWarningsAreListedForBothLanguages() =>
        Assert.Equal(RequiredBeforeStarting.Keys.OrderBy(x => x), RequiredBeforeStartingEn.Keys.OrderBy(x => x));

    [Fact]
    public void RiskyGuidesWarnBeforeStarting()
    {
        foreach (var kv in RequiredBeforeStarting)
        {
            var path = GuidePath("uk", kv.Key);
            Assert.True(File.Exists(path), "no guide for " + kv.Key);
            Assert.True(Section(File.ReadAllText(path), BeforeStarting("uk")).IndexOf(kv.Value, StringComparison.OrdinalIgnoreCase) >= 0,
                kv.Key + ": «Перед початком» must mention «" + kv.Value + "»");
        }
    }

    [Fact]
    public void RiskyEnglishGuidesWarnBeforeStarting()
    {
        foreach (var kv in RequiredBeforeStartingEn)
            Assert.True(File.Exists(GuidePath("en", kv.Key)) && Section(File.ReadAllText(GuidePath("en", kv.Key)), BeforeStarting("en")).IndexOf(kv.Value, StringComparison.OrdinalIgnoreCase) >= 0,
                kv.Key + ": “Before you start” must mention “" + kv.Value + "”");
    }

    // ----- English guides are translations of the Ukrainian ones -----

    static readonly Regex PowerShellBlock = new Regex("```powershell\\n(.*?)```", RegexOptions.Singleline);

    internal static List<string> PowerShellBlocks(string guideText) =>
        PowerShellBlock.Matches(guideText.Replace("\r\n", "\n")).Cast<Match>().Select(m => m.Groups[1].Value).ToList();

    [Fact]
    public void EveryUkrainianGuideHasAnEnglishTranslation()
    {
        var missing = GuideFiles("uk").Select(Path.GetFileName).Where(n => !File.Exists(Path.Combine(GuidesDir("en"), n!))).ToList();
        Assert.True(missing.Count == 0, "no English guide for: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryEnglishGuideHasAUkrainianOriginal()
    {
        var orphans = GuideFiles("en").Select(Path.GetFileName).Where(n => !File.Exists(Path.Combine(GuidesDir("uk"), n!))).ToList();
        Assert.True(orphans.Count == 0, "no Ukrainian guide for: " + string.Join(", ", orphans));
    }

    static readonly Regex Quoted = new Regex("'[^'\\n]*'|\"[^\"\\n]*\"");
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");

    /// <summary>Null when the English block runs the same command as the Ukrainian one: identical outside quoted strings,
    /// identical quoted strings, except that a Ukrainian placeholder or description ('НазваЗавдання') is translated.</summary>
    internal static string CommandDifference(string uk, string en)
    {
        if (Quoted.Replace(uk, "Q") != Quoted.Replace(en, "Q")) return "commands differ";
        var u = Quoted.Matches(uk).Cast<Match>().Select(m => m.Value).ToList();
        var e = Quoted.Matches(en).Cast<Match>().Select(m => m.Value).ToList();
        for (int i = 0; i < u.Count; i++)
        {
            if (!Cyrillic.IsMatch(u[i]) && u[i] != e[i]) return u[i] + " changed to " + e[i];
            if (Cyrillic.IsMatch(e[i])) return e[i] + " is not translated";
        }
        return null;
    }

    [Theory]
    [InlineData("Set-Service -Name 'НазваСлужби' -StartupType Manual", "Set-Service -Name 'ServiceName' -StartupType Manual", true)]
    [InlineData("Checkpoint-Computer -Description \"WinAudit: перед\" -RestorePointType X", "Checkpoint-Computer -Description \"WinAudit: before\" -RestorePointType X", true)]
    [InlineData("Set-Service -Name 'НазваСлужби' -StartupType Manual", "Set-Service -Name 'ServiceName' -StartupType Disabled", false)]
    [InlineData("Get-Item 'HKLM:\\SOFTWARE\\A'", "Get-Item 'HKLM:\\SOFTWARE\\B'", false)]
    [InlineData("Stop-Service -Name 'НазваСлужби'", "Stop-Service -Name 'НазваСлужби'", false)]
    [InlineData("Get-Item 'a'", "Get-Item 'a'; Remove-Item 'b'", false)]
    public void CommandDifference_AllowsOnlyTranslatedPlaceholders(string uk, string en, bool same) =>
        Assert.Equal(same, CommandDifference(uk, en) == null);

    [Fact]
    public void EnglishGuidesRunTheSameCommandsAsUkrainian()
    {
        foreach (var en in GuideFiles("en"))
        {
            var uk = Path.Combine(GuidesDir("uk"), Path.GetFileName(en));
            if (!File.Exists(uk)) continue; // EveryEnglishGuideHasAUkrainianOriginal
            var u = PowerShellBlocks(File.ReadAllText(uk));
            var e = PowerShellBlocks(File.ReadAllText(en));
            Assert.True(u.Count == e.Count, Path.GetFileName(en) + ": " + e.Count + " powershell blocks, the Ukrainian guide has " + u.Count);
            for (int i = 0; i < u.Count; i++)
            {
                var d = CommandDifference(u[i], e[i]);
                Assert.True(d == null, Path.GetFileName(en) + ", powershell block " + (i + 1) + ": " + d);
            }
        }
    }
}
