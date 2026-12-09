using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

public class TextsTests
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");
    static readonly Regex Placeholder = new Regex(@"\{(\d+)[^}]*\}");

    [Theory]
    [InlineData("auto", "uk", "uk")]
    [InlineData("auto", "ru", "en")]
    [InlineData("auto", "en", "en")]
    [InlineData("auto", null, "en")]
    [InlineData("en", "uk", "en")]
    [InlineData("uk", "de", "uk")]
    [InlineData("xx", "uk", "uk")]
    public void Resolve_PicksUkrainianOnlyForUkrainianWindowsUnlessChosen(string choice, string ui, string expected)
    {
        Assert.Equal(expected, LanguageChoice.Resolve(choice, ui));
    }

    [Fact]
    public void Normalize_UnknownIsAuto()
    {
        Assert.Equal(LanguageChoice.Auto, LanguageChoice.Normalize("xx"));
        Assert.Equal(LanguageChoice.Auto, LanguageChoice.Normalize(null));
        Assert.Equal(LanguageChoice.En, LanguageChoice.Normalize(" EN "));
    }

    [Fact]
    public void App_EmbedsTheTextsLikeTheCore()
    {
        // The app compiles the core sources itself, so the core's embedded texts must be embedded in the app too.
        var root = WinAudit.Core.Tests.RemediationFilesTests.RepoRoot();
        var app = File.ReadAllText(Path.Combine(root, "src", "WinAudit", "WinAudit.csproj"));
        Assert.Contains("<EmbeddedResource Include=\"..\\WinAudit.Core\\Texts\\*.json\" LogicalName=\"Texts.%(Filename).json\" />", app);
    }

    [Fact]
    public void Get_ReturnsTheLanguageText()
    {
        Assert.Equal("WinAudit", Texts.Get("uk", "app.name"));
        Assert.Equal("WinAudit", Texts.Get("en", "app.name"));
    }

    [Fact]
    public void Get_FormatsArgumentsAndTranslatesTextRefs()
    {
        Assert.Equal("x WinAudit 5", Texts.Format("en", "x {0} {1}", new TextRef("app.name"), 5));
    }

    [Fact]
    public void Get_MissingKeyReturnsTheKey()
    {
        Assert.Equal("no.such.key", Texts.Get("en", "no.such.key"));
        Assert.False(Texts.Has("en", "no.such.key"));
    }

    [Fact]
    public void Get_UnknownLanguageFallsBackToUkrainian()
    {
        Assert.Equal(Texts.Get("uk", "app.name"), Texts.Get("fr", "app.name"));
    }

    [Fact]
    public void BothLanguagesHaveTheSameKeys()
    {
        var uk = Texts.Keys("uk").OrderBy(k => k).ToList();
        var en = Texts.Keys("en").OrderBy(k => k).ToList();
        Assert.Equal(uk.Except(en).ToList(), new string[0]);
        Assert.Equal(en.Except(uk).ToList(), new string[0]);
    }

    [Fact]
    public void BothLanguagesUseTheSamePlaceholders()
    {
        foreach (var key in Texts.Keys("uk"))
        {
            var a = string.Join(",", Placeholder.Matches(Texts.Raw("uk", key)).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x));
            var b = string.Join(",", Placeholder.Matches(Texts.Raw("en", key) ?? "").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x));
            Assert.True(a == b, key + ": uk {" + a + "} vs en {" + b + "}");
        }
    }

    [Fact]
    public void EnglishTextsHaveNoCyrillic()
    {
        foreach (var key in Texts.Keys("en"))
            Assert.False(Cyrillic.IsMatch(Texts.Raw("en", key)), key + ": " + Texts.Raw("en", key));
    }

    [Fact]
    public void Settings_LanguageRoundTripsAndDefaultsToAuto()
    {
        var root = Path.Combine(Path.GetTempPath(), "wa-lang-" + System.Guid.NewGuid().ToString("N"));
        try
        {
            var exe = Path.Combine(root, "exe"); Directory.CreateDirectory(exe);
            Assert.Equal(LanguageChoice.Auto, SettingsStore.Load(exe, root).Language);
            SettingsStore.Save(new AppSettings { Language = LanguageChoice.En }, exe, root);
            Assert.Equal(LanguageChoice.En, SettingsStore.Load(exe, root).Language);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Cli_LangOption()
    {
        Assert.Equal("en", CommandLine.Parse(new[] { "/scan:all", "/lang:en" }).Lang);
        Assert.Equal("uk", CommandLine.Parse(new[] { "/lang:UK" }).Lang);
        Assert.Null(CommandLine.Parse(new[] { "/scan:all" }).Lang);
        Assert.NotNull(CommandLine.Parse(new[] { "/lang:fr" }).Error);
    }
}
