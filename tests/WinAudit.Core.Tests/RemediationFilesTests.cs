using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace WinAudit.Core.Tests;

/// <summary>Checks the plain-text guide sources in remediations/ (they are packed into the exe by CI).</summary>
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

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "WinAudit.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    internal static string GuidesDir() => Path.Combine(RepoRoot(), "remediations");

    internal static IEnumerable<string> GuideFiles() =>
        Directory.GetFiles(GuidesDir(), "*.md")
            .Where(f => !string.Equals(Path.GetFileName(f), "README.md", StringComparison.OrdinalIgnoreCase));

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
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F(?:K|Text)?\\(\"([^\"]+)\",(?:\\s*\"[^\"]*\",)?[^,\\n]*Severity\\.Critical"))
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

    [Fact]
    public void AllCriticalFindingsHaveGuides()
    {
        var missing = CriticalIds().Where(id => !File.Exists(Path.Combine(GuidesDir(), id + ".md"))).OrderBy(x => x).ToList();
        Assert.True(missing.Count == 0, "no guide for: " + string.Join(", ", missing));
    }

    [Fact]
    public void AllWarningFindingsHaveGuides()
    {
        var missing = WarningIds().Where(id => !File.Exists(Path.Combine(GuidesDir(), id + ".md"))).OrderBy(x => x).ToList();
        Assert.True(missing.Count == 0, "no guide for: " + string.Join(", ", missing));
    }

    [Fact]
    public void GuidesFolderHasAtLeastOneGuide()
    {
        Assert.True(Directory.Exists(GuidesDir()), "remediations/ folder is missing");
        Assert.NotEmpty(GuideFiles());
        Assert.True(File.Exists(Path.Combine(GuidesDir(), "README.md")));
    }

    [Fact]
    public void KnownIdsAreReadFromRuleSources()
    {
        var ids = KnownIds();
        Assert.Contains("net.db.exposed", ids);
        Assert.Contains("pol.tools.blocked", ids);
        Assert.Contains("acc.uac.off", ids);
    }

    [Fact]
    public void EveryGuideIsNamedAfterAKnownFinding()
    {
        var ids = KnownIds();
        var unknown = GuideFiles().Select(Path.GetFileNameWithoutExtension).Where(n => !ids.Contains(n!)).ToList();
        Assert.True(unknown.Count == 0, "unknown finding ids: " + string.Join(", ", unknown));
    }

    [Fact]
    public void EveryGuideHasAllSixHeadingsInOrder()
    {
        foreach (var f in GuideFiles())
        {
            var lines = File.ReadAllLines(f).Select(l => l.TrimEnd()).ToList();
            var positions = Headings.Select(h => lines.IndexOf(h)).ToList();
            for (int i = 0; i < Headings.Length; i++)
                Assert.True(positions[i] >= 0, Path.GetFileName(f) + ": missing '" + Headings[i] + "'");
            Assert.True(positions.SequenceEqual(positions.OrderBy(p => p)), Path.GetFileName(f) + ": headings out of order");
        }
    }

    [Fact]
    public void EveryGuidePacksAndRendersWithCommands()
    {
        var key = SecretBox.NewKey();
        var guides = GuideFiles().ToDictionary(f => Path.GetFileNameWithoutExtension(f)!, File.ReadAllText);
        var pack = RemediationPack.Open(RemediationPack.Build(guides, key), key);
        foreach (var id in guides.Keys)
        {
            var html = GuideMarkdown.ToHtml(pack.Get(id));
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
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F(?:K|Text)?\\(\"([^\"]+)\",(?:\\s*\"[^\"]*\",)?[^,\\n]*Severity\\.Warning"))
                ids.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs")), "Id = \"([^\"]+)\", Severity = Severity\\.Warning"))
            ids.Add(m.Groups[1].Value);
        ids.ExceptWith(CriticalIds());
        return ids;
    }

    public static readonly string[] PlannedWarningIds =
    {
        "acc.autologon", "acc.uac.silent", "sys.bitlocker.off", "sys.secureBoot.off",
        "fw.off", "net.rdp.enabled", "net.remoteTool", "net.share.everyone", "prot.exclusions",
        "upd.notifyOnly", "upd.pending", "upd.stale", "upd.win10",
        "lic.hosts.other", "lic.notActivated", "lic.repack", "auto.suspiciousTasks", "auto.unsigned", "br.forcedExtensions",
        "pol.defender.off", "pol.firewall.off", "pol.remote.weak", "pol.restore.off", "pol.smartscreen.off",
        "pol.updates.off", "pol.updates.wsus", "pol.user.restricted",
    };

    /// <summary>id → phrase that must appear (any case) in the guide's "Перед початком" section.</summary>
    public static readonly Dictionary<string, string> RequiredBeforeStarting = new Dictionary<string, string>
    {
        { "acc.autologon", "пароль" },
        { "sys.bitlocker.off", "ключ відновлення" },
        { "sys.secureBoot.off", "MBR" },
        { "fw.off", "інші комп'ютери" },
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
    public void GuideExists(string id) =>
        Assert.True(File.Exists(Path.Combine(GuidesDir(), id + ".md")), "no guide for " + id);

    [Fact]
    public void NoGuideUsesNestedLists()
    {
        var nested = new Regex(@"^[ \t]+(-|\d+\.)\s", RegexOptions.Multiline);
        foreach (var f in GuideFiles()) Assert.False(nested.IsMatch(File.ReadAllText(f)), Path.GetFileName(f) + ": nested list");
    }

    [Fact]
    public void NoGuideDownloadsOrRunsRemoteCode()
    {
        var bad = new Regex(@"(?i)\b(Invoke-WebRequest|iwr|Invoke-RestMethod|irm|Invoke-Expression|iex|curl|wget|Start-BitsTransfer|DownloadString|DownloadFile|Install-Module|PSWindowsUpdate)\b");
        foreach (var f in GuideFiles())
        {
            var m = bad.Match(File.ReadAllText(f));
            Assert.False(m.Success, Path.GetFileName(f) + ": " + m.Value);
        }
    }

    [Fact]
    public void GuideCrossReferencesNameRealFindings()
    {
        var src = Path.Combine(RepoRoot(), "src", "WinAudit.Core");
        var text = string.Concat(Directory.GetFiles(Path.Combine(src, "Rules"), "*.cs").Select(File.ReadAllText))
                   + File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs"))
                   + string.Concat(Texts.Keys("uk").Select(k => Texts.Raw("uk", k) + "\n"));
        foreach (var f in GuideFiles())
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "знахід\\w*\\s+«([^»]+)»"))
                foreach (var part in m.Groups[1].Value.Split('…').Select(p => p.Trim(' ', '.')).Where(p => p.Length > 0))
                    Assert.True(text.Contains(part), Path.GetFileName(f) + ": no finding titled «" + m.Groups[1].Value + "»");
    }

    [Fact]
    public void PolicyGuidesSendOrganisationsToTheirAdmin()
    {
        foreach (var f in GuideFiles().Where(f => Path.GetFileName(f).StartsWith("pol.", StringComparison.Ordinal)))
            Assert.Contains("адміністратор", Section(File.ReadAllText(f), "## Перед початком"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RiskyGuidesWarnBeforeStarting()
    {
        foreach (var kv in RequiredBeforeStarting)
        {
            var path = Path.Combine(GuidesDir(), kv.Key + ".md");
            Assert.True(File.Exists(path), "no guide for " + kv.Key);
            Assert.True(Section(File.ReadAllText(path), "## Перед початком").IndexOf(kv.Value, StringComparison.OrdinalIgnoreCase) >= 0,
                kv.Key + ": «Перед початком» must mention «" + kv.Value + "»");
        }
    }
}
