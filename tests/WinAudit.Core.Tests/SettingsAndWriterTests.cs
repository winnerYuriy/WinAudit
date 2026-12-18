using System;
using System.IO;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class SettingsAndWriterTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "winaudit-tests-" + Guid.NewGuid().ToString("N"));
    public SettingsAndWriterTests() { Directory.CreateDirectory(_root); }
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    static readonly DateTime At = new DateTime(2026, 12, 4, 15, 30, 0);
    static ReportBundle Bundle() => new ReportBundle { ClientHtml = "<p>клієнт</p>", TechHtml = "<p>тех</p>", DataJson = "{}" };

    [Fact]
    public void Settings_OnlineVersionCheckDefaultsFalse()
    {
        Assert.False(new AppSettings().OnlineVersionCheck);
        Assert.False(SettingsStore.Load(Path.Combine(_root, "none"), Path.Combine(_root, "none2")).OnlineVersionCheck);
    }

    [Fact]
    public void Settings_OnlineVersionCheckRoundTrips()
    {
        Directory.CreateDirectory(_root);
        SettingsStore.Save(new AppSettings { OnlineVersionCheck = true }, _root, _root);
        Assert.Contains("\"onlineVersionCheck\": true", File.ReadAllText(Path.Combine(_root, SettingsStore.FileName)));
        Assert.True(SettingsStore.Load(_root, _root).OnlineVersionCheck);
    }

    [Fact]
    public void Settings_OldFileWithoutFieldLoads()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, SettingsStore.FileName), "{\"reportsFolder\":\"D:\\\\R\",\"theme\":\"dark\"}");
        var s = SettingsStore.Load(_root, _root);
        Assert.False(s.OnlineVersionCheck);
        Assert.Equal("D:\\R", s.ReportsFolder);
    }

    [Fact]
    public void FolderName_SanitizesIllegalChars() =>
        Assert.Equal("PC1_2026-12-04_1530_Іваненко_ _№5__ПК_", ReportWriter.FolderName("PC1", At, "Іваненко: <№5>/ПК?"));

    [Fact]
    public void FolderName_NoClient()
    {
        Assert.Equal("PC1_2026-12-04_1530", ReportWriter.FolderName("PC1", At, null));
        Assert.Equal("PC1_2026-12-04_1530", ReportWriter.FolderName("PC1", At, "   "));
    }

    [Fact]
    public void FolderName_TrimsTrailingDotsAndLimits40()
    {
        Assert.Equal("PC1_2026-12-04_1530_Фірма", ReportWriter.FolderName("PC1", At, "Фірма. . "));
        var name = ReportWriter.FolderName("PC1", At, new string('я', 100));
        Assert.Equal(40, name.Substring("PC1_2026-12-04_1530_".Length).Length);
    }

    [Fact]
    public void FolderName_ControlCharsReplaced() =>
        Assert.Equal("PC1_2026-12-04_1530_a_b", ReportWriter.FolderName("PC1", At, "a\tb"));

    [Fact]
    public void Write_CreatesThreeFilesWithBom()
    {
        var dir = ReportWriter.Write(Bundle(), "PC1_2026-12-04_1530", _root, Path.Combine(_root, "desk"));
        Assert.Equal(Path.Combine(_root, "Звіти", "PC1_2026-12-04_1530"), dir);
        foreach (var f in new[] { "Короткий-звіт.html", "Детальний-звіт.html", "data.json" })
        {
            var bytes = File.ReadAllBytes(Path.Combine(dir, f));
            Assert.True(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, f);
        }
        Assert.Equal("<p>клієнт</p>", File.ReadAllText(Path.Combine(dir, "Короткий-звіт.html")));
    }

    [Fact]
    public void Write_SkipsNullParts()
    {
        var dir = ReportWriter.Write(new ReportBundle { ClientHtml = "x", TechHtml = null, DataJson = "{}" }, "F", _root, _root);
        Assert.True(File.Exists(Path.Combine(dir, "Короткий-звіт.html")));
        Assert.False(File.Exists(Path.Combine(dir, "Детальний-звіт.html")));
    }

    [Fact]
    public void Write_BaseDirReadOnly_FallsBackToDesktop()
    {
        var blocker = Path.Combine(_root, "file-not-dir");
        File.WriteAllText(blocker, "x");
        var desk = Path.Combine(_root, "Desktop");
        var dir = ReportWriter.Write(Bundle(), "F", blocker, desk);
        Assert.StartsWith(desk, dir);
        Assert.True(File.Exists(Path.Combine(dir, "data.json")));
    }

    [Fact]
    public void Write_ExistingFolder_GetsSuffix()
    {
        var a = ReportWriter.Write(Bundle(), "F", _root, _root);
        var b = ReportWriter.Write(Bundle(), "F", _root, _root);
        Assert.NotEqual(a, b);
        Assert.EndsWith("F_2", b);
    }

    [Fact]
    public void Write_CyrillicPathWithSpaces_Works()
    {
        var baseDir = Path.Combine(_root, "Тест папка", "з пробілами");
        var dir = ReportWriter.Write(Bundle(), "ПК_2026", baseDir, _root);
        Assert.StartsWith(baseDir, dir);
        Assert.True(File.Exists(Path.Combine(dir, "Детальний-звіт.html")));
    }

    [Fact]
    public void CopyClientToDesktop_CopiesFile()
    {
        var dir = ReportWriter.Write(Bundle(), "PC1_2026-12-04_1530", _root, _root);
        var desk = Path.Combine(_root, "Робочий стіл");
        var copy = ReportWriter.CopyClientToDesktop(Path.Combine(dir, "Короткий-звіт.html"), desk, "PC1_2026-12-04_1530");
        Assert.Equal(Path.Combine(desk, "Короткий-звіт_PC1_2026-12-04_1530.html"), copy);
        Assert.Equal("<p>клієнт</p>", File.ReadAllText(copy));
    }

    [Fact]
    public void Settings_MissingFile_Defaults()
    {
        var s = SettingsStore.Load(Path.Combine(_root, "exe"), Path.Combine(_root, "appdata"));
        Assert.Equal("", s.ReportsFolder);
        Assert.False(s.AnonymizeMachineName);
    }

    [Fact]
    public void Settings_RoundTrip()
    {
        var exe = Path.Combine(_root, "exe"); Directory.CreateDirectory(exe);
        var path = SettingsStore.Save(new AppSettings { AnonymizeMachineName = true, ReportsFolder = "D:\\Звіти \"нові\"", Theme = ThemeChoice.Light },
                                      exe, Path.Combine(_root, "appdata"));
        Assert.Equal(Path.Combine(exe, "settings.json"), path);
        var s = SettingsStore.Load(exe, Path.Combine(_root, "appdata"));
        Assert.True(s.AnonymizeMachineName);
        Assert.Equal("D:\\Звіти \"нові\"", s.ReportsFolder);
        Assert.Equal(ThemeChoice.Light, s.Theme);
    }

    [Fact]
    public void Settings_SaveDropsLegacyContactFields()
    {
        var exe = Path.Combine(_root, "exe"); Directory.CreateDirectory(exe);
        var file = Path.Combine(exe, "settings.json");
        File.WriteAllText(file, "{\"serviceName\":\"S\",\"technicianName\":\"T\",\"phone\":\"+380\",\"email\":\"a@b.c\",\"website\":\"w\",\"logoBase64\":\"AAA\",\"logoMime\":\"image/png\",\"theme\":\"dark\",\"reportsFolder\":\"D:\\\\R\"}");
        var appData = Path.Combine(_root, "appdata");
        SettingsStore.Save(SettingsStore.Load(exe, appData), exe, appData);
        var text = File.ReadAllText(file);
        foreach (var key in new[] { "serviceName", "technicianName", "phone", "email", "website", "logoBase64", "logoMime" })
            Assert.DoesNotContain("\"" + key + "\"", text);
        var s = SettingsStore.Load(exe, appData);
        Assert.Equal(ThemeChoice.Dark, s.Theme);
        Assert.Equal("D:\\R", s.ReportsFolder);
    }

    [Fact]
    public void Settings_CorruptJson_Defaults()
    {
        var exe = Path.Combine(_root, "exe"); Directory.CreateDirectory(exe);
        File.WriteAllText(Path.Combine(exe, "settings.json"), "{ broken");
        Assert.Equal("", SettingsStore.Load(exe, _root).ReportsFolder);
    }

    [Fact]
    public void Settings_SaveFallsBackToAppData()
    {
        var blocker = Path.Combine(_root, "exe-file");
        File.WriteAllText(blocker, "x");
        var appData = Path.Combine(_root, "appdata");
        var path = SettingsStore.Save(new AppSettings { ReportsFolder = "S" }, blocker, appData);
        Assert.Equal(Path.Combine(appData, "WinAudit", "settings.json"), path);
        Assert.Equal("S", SettingsStore.Load(blocker, appData).ReportsFolder);
    }

    [Fact]
    public void Settings_LegacyAuditAppFolder_StillLoaded()
    {
        // settings saved by v0.1.x to %APPDATA%\AuditApp must survive the rename to WinAudit
        var appData = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(Path.Combine(appData, "AuditApp"));
        File.WriteAllText(Path.Combine(appData, "AuditApp", "settings.json"), "{\"reportsFolder\":\"D:\\\\Old\",\"theme\":\"dark\"}");
        var s = SettingsStore.Load(Path.Combine(_root, "exe"), appData);
        Assert.Equal("D:\\Old", s.ReportsFolder);
        Assert.Equal("dark", s.Theme);
    }

    [Fact]
    public void Settings_NewWinAuditFolder_WinsOverLegacy()
    {
        var appData = Path.Combine(_root, "appdata");
        Directory.CreateDirectory(Path.Combine(appData, "AuditApp"));
        Directory.CreateDirectory(Path.Combine(appData, "WinAudit"));
        File.WriteAllText(Path.Combine(appData, "AuditApp", "settings.json"), "{\"theme\":\"dark\"}");
        File.WriteAllText(Path.Combine(appData, "WinAudit", "settings.json"), "{\"theme\":\"light\"}");
        Assert.Equal("light", SettingsStore.Load(Path.Combine(_root, "exe"), appData).Theme);
    }
}
