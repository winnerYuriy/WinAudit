using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using WinAudit.Core.Rules;
using Xunit;

/// <summary>Finding texts come from the catalog by key, in the language the rules are evaluated in.</summary>
public class RuleTextsTests
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");

    static readonly Regex FindingIdLiteral = new Regex(@"""((?:lic|prot|upd|fw|net|acc|sys|auto|sw|br)\.[a-zA-Z0-9.]+)""");

    static string RulesDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "WinAudit.Core", "Rules"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "WinAudit.Core", "Rules");
    }

    /// <summary>Every text key the rules name: R.F("id", …), R.Ok("id", …) use the id; R.FK/R.OkK name the key second.</summary>
    static IEnumerable<string> RuleKeys()
    {
        var byId = new Regex(@"R\.(?:F|Ok)\(\s*""([a-zA-Z0-9.]+)""");
        var byKey = new Regex(@"R\.(?:FK|OkK)\(\s*""[a-zA-Z0-9.]+""\s*,\s*""([a-zA-Z0-9.]+)""");
        foreach (var file in Directory.GetFiles(RulesDir(), "*.cs"))
        {
            var src = File.ReadAllText(file);
            foreach (Match m in byId.Matches(src)) yield return m.Groups[1].Value;
            foreach (Match m in byKey.Matches(src)) yield return m.Groups[1].Value;
            // Variant keys picked by a condition (known ? "upd.stale" : "upd.stale.unknown"): any literal shaped like a finding id.
            foreach (Match m in FindingIdLiteral.Matches(src)) yield return m.Groups[1].Value;
        }
    }

    [Fact]
    public void Join_OverflowInEnglish()
    {
        var items = new[] { "a", "b", "c", "d", "e", "f", "g" };
        Assert.Equal("a, b, c, d, e, and 2 more", Texts.Format("en", "{0}", R.Join(items)));
        Assert.Equal("a, b, c, d, e та ще 2", Texts.Format("uk", "{0}", R.Join(items)));
        Assert.Equal("a, b", Texts.Format("en", "{0}", R.Join(new[] { "a", "b" })));
    }

    [Fact]
    public void FriendlyProduct_EmptyNameTranslated()
    {
        Assert.Equal("Microsoft product", Texts.Format("en", "{0}", R.FriendlyProduct(null)));
        Assert.Equal("Продукт Microsoft", Texts.Format("uk", "{0}", R.FriendlyProduct("")));
        Assert.Equal("Office 16", Texts.Format("en", "{0}", R.FriendlyProduct("Office 16, Office16ProPlusVL_KMS_Client edition")));
    }

    [Fact]
    public void Finding_WithTextRefArgument_EnglishHasNoCyrillic()
    {
        var scan = TestScan.Of("{\"section\":\"license\",\"data\":{\"partOfDomain\":false,\"products\":[{\"name\":null,\"status\":\"Notification\",\"kmsClient\":false}]}}");
        var en = RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4), "en").Single(f => f.Id == "lic.notActivated");
        Assert.Equal("Microsoft product is not activated", en.Client.Title);
        Assert.False(Cyrillic.IsMatch(en.Client.Title + en.Client.Risk + en.Client.Action));
        var uk = RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4)).Single(f => f.Id == "lic.notActivated");
        Assert.Equal("Продукт Microsoft не активовано", uk.Client.Title);
    }

    [Fact]
    public void EveryRuleKey_HasTitleInBothLanguages()
    {
        var keys = RuleKeys().Distinct().ToList();
        Assert.NotEmpty(keys);
        foreach (var key in keys)
        {
            Assert.True(Texts.Has("uk", key + ".title"), "uk " + key + ".title");
            Assert.True(Texts.Has("en", key + ".title"), "en " + key + ".title");
            foreach (var part in new[] { ".risk", ".action" })
                Assert.True(Texts.Has("uk", key + part) == Texts.Has("en", key + part), key + part + " in one language only");
        }
    }

    [Fact]
    public void Sections_TitlesAndDescriptionsInBothLanguages()
    {
        foreach (var s in SectionCatalog.All)
        {
            Assert.False(Cyrillic.IsMatch(s.TitleIn("en") + s.DescriptionIn("en")), s.Id);
            Assert.Equal(s.Title, s.TitleIn("uk"));
            Assert.Equal(s.Description, s.DescriptionIn("uk"));
        }
        Assert.Equal("Firewall", SectionCatalog.Find("firewall").TitleIn("en"));
    }

    [Fact]
    public void Policies_GroupsAndMeaningsInBothLanguages()
    {
        foreach (var g in PolicyCatalog.Groups)
            foreach (var part in new[] { ".title", ".risk", ".action" })
            {
                Assert.True(Texts.Has("uk", g.Id + part), "uk " + g.Id + part);
                Assert.True(Texts.Has("en", g.Id + part), "en " + g.Id + part);
            }
        var src = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RulesDir()), "Policies", "PolicyCatalog.cs"));
        var keys = Regex.Matches(src, @"""(policy\.[A-Za-z0-9.]+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        Assert.True(keys.Count > 50, "policy keys found: " + keys.Count);
        foreach (var k in keys.Where(k => !k.EndsWith(".")))
            Assert.True(Texts.Has("uk", k) && Texts.Has("en", k), k);
        foreach (var prof in new[] { "DomainProfile", "StandardProfile", "PublicProfile" })
            Assert.True(Texts.Has("en", "policy.EnableFirewall." + prof), prof);
    }

    [Fact]
    public void Policies_EnglishFindingAndEvidence()
    {
        var scan = TestScan.Of("{\"section\":\"policies\",\"data\":{\"entries\":[" +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\Windows Defender\",\"name\":\"DisableAntiSpyware\",\"value\":\"1\"}," +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\WindowsFirewall\\\\PublicProfile\",\"name\":\"EnableFirewall\",\"value\":\"0\"}," +
            "{\"key\":\"HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\Policies\\\\Microsoft\\\\Windows\\\\WindowsCopilot\",\"name\":\"TurnOffWindowsCopilot\",\"value\":\"1\"}]}}");
        var findings = RulesEngine.Evaluate(scan, new DateTime(2026, 12, 4), "en").Where(f => f.Section == "policies").ToList();
        Assert.Equal(new[] { "pol.defender.off", "pol.firewall.off", "pol.tweaks" }, findings.Select(f => f.Id).OrderBy(x => x));
        foreach (var f in findings)
        {
            Assert.False(Cyrillic.IsMatch(f.Client.Title + f.Client.Risk + f.Client.Action), f.Id);
            Assert.False(Cyrillic.IsMatch(Json.Serialize(f.Tech.Evidence)), f.Id + " evidence: " + Json.Serialize(f.Tech.Evidence));
        }
        Assert.Contains("The firewall is turned off (public network)", Json.Serialize(findings.Single(f => f.Id == "pol.firewall.off").Tech.Evidence));
        Assert.Equal("Windows features changed by policies: 1", findings.Single(f => f.Id == "pol.tweaks").Client.Title);
    }
}
