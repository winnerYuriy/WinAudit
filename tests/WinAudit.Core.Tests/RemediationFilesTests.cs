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
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "R\\.F\\(\"([^\"]+)\""))
                ids.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(src, "Policies", "PolicyCatalog.cs")), "Id = \"([^\"]+)\""))
            ids.Add(m.Groups[1].Value);
        return ids;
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
}
