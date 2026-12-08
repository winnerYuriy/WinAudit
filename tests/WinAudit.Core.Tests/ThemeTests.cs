using System.IO;
using WinAudit.Core;
using Xunit;

public class ThemeTests
{
    [Theory]
    [InlineData("light", 0, false)]
    [InlineData("light", 1, false)]
    [InlineData("dark", 1, true)]
    [InlineData("dark", null, true)]
    [InlineData("system", 0, true)]      // Windows: AppsUseLightTheme = 0 → dark apps
    [InlineData("system", 1, false)]
    [InlineData("system", null, false)]  // value missing (older Windows 10) → light
    [InlineData("", 0, true)]            // missing setting behaves as system
    [InlineData("rainbow", 0, true)]     // unknown value behaves as system
    public void IsDark_ResolvesChoiceAndWindowsSetting(string choice, int? appsUseLightTheme, bool dark) =>
        Assert.Equal(dark, ThemeChoice.IsDark(choice, appsUseLightTheme));

    [Theory]
    [InlineData(null, "system")]
    [InlineData("", "system")]
    [InlineData("DARK", "dark")]
    [InlineData(" light ", "light")]
    [InlineData("rainbow", "system")]
    public void Normalize(string raw, string expected) => Assert.Equal(expected, ThemeChoice.Normalize(raw));

    [Fact]
    public void Settings_DefaultThemeIsSystem() => Assert.Equal("system", new AppSettings().Theme);

    [Fact]
    public void Settings_ThemeRoundTripsAndOldFilesDefaultToSystem()
    {
        var root = Path.Combine(Path.GetTempPath(), "theme-" + System.Guid.NewGuid().ToString("N"));
        var exe = Path.Combine(root, "exe"); Directory.CreateDirectory(exe);
        try
        {
            SettingsStore.Save(new AppSettings { Theme = "dark" }, exe, Path.Combine(root, "appdata"));
            Assert.Equal("dark", SettingsStore.Load(exe, Path.Combine(root, "appdata")).Theme);

            File.WriteAllText(Path.Combine(exe, "settings.json"), "{\"serviceName\":\"X\"}");   // file from v0.1.0
            Assert.Equal("system", SettingsStore.Load(exe, Path.Combine(root, "appdata")).Theme);
        }
        finally { Directory.Delete(root, true); }
    }
}
