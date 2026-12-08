using System;
using System.IO;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class LicenseStoreTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "wa-lic-" + Guid.NewGuid().ToString("N"));
    string AppData => Path.Combine(_root, "appdata");
    string ExeDir => Path.Combine(_root, "exe");

    public LicenseStoreTests() { Directory.CreateDirectory(AppData); Directory.CreateDirectory(ExeDir); }
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    [Fact]
    public void Load_PrefersAppData()
    {
        Directory.CreateDirectory(Path.Combine(AppData, "WinAudit"));
        File.WriteAllText(Path.Combine(AppData, "WinAudit", "license.key"), "A");
        File.WriteAllText(Path.Combine(ExeDir, "license.key"), "B");
        Assert.Equal("A", LicenseStore.Load(AppData, ExeDir));
    }

    [Fact]
    public void Load_FallsBackToExeDir()
    {
        File.WriteAllText(Path.Combine(ExeDir, "license.key"), "B");
        Assert.Equal("B", LicenseStore.Load(AppData, ExeDir));
    }

    [Fact]
    public void Find_ReturnsPathOfTheFileLoadUses()
    {
        File.WriteAllText(Path.Combine(ExeDir, "license.key"), "B");
        Assert.Equal(Path.Combine(ExeDir, "license.key"), LicenseStore.Find(AppData, ExeDir));
        Directory.CreateDirectory(Path.Combine(AppData, "WinAudit"));
        File.WriteAllText(Path.Combine(AppData, "WinAudit", "license.key"), "A");
        Assert.Equal(Path.Combine(AppData, "WinAudit", "license.key"), LicenseStore.Find(AppData, ExeDir));
    }

    [Fact]
    public void Find_NoneReturnsNull() => Assert.Null(LicenseStore.Find(AppData, ExeDir));

    [Fact]
    public void Hint_Pro_SaysWhereTheFileIsAndHowToRestoreIt()
    {
        var h = LicenseHelp.SettingsHint(true, @"C:\Users\u\AppData\Roaming\WinAudit\license.key");
        Assert.Contains(@"C:\Users\u\AppData\Roaming\WinAudit\license.key", h);
        Assert.Contains("копію", h);
        Assert.Contains("«Завантажити файл ліцензії…»", h);
        Assert.Contains("код комп'ютера", h);
        Assert.DoesNotContain("Щоб отримати WinAudit Pro", h);
    }

    [Fact]
    public void Hint_Lite_ExplainsBuyingAndALostFile()
    {
        var h = LicenseHelp.SettingsHint(false, null);
        Assert.Contains("Щоб отримати WinAudit Pro, надішліть код комп'ютера продавцю.", h);
        Assert.Contains("повторно", h);
        Assert.Contains(ProductInfo.PurchaseContacts, h);
    }

    [Fact]
    public void Load_NoneReturnsNull() => Assert.Null(LicenseStore.Load(AppData, ExeDir));

    [Fact]
    public void Install_CopiesToAppData()
    {
        var src = Path.Combine(_root, "license-WA-000001.key");
        File.WriteAllText(src, "LIC");
        var target = LicenseStore.Install(src, AppData);
        Assert.Equal(Path.Combine(AppData, "WinAudit", "license.key"), target);
        Assert.Equal("LIC", File.ReadAllText(target));
    }

    static JournalEntry E(string id, string name, DateTime issued) =>
        new JournalEntry { Id = id, Name = name, MachineCode = "WA1-AAAAA", Issued = issued, UpdatesUntil = issued.AddYears(1) };

    [Fact]
    public void Journal_RoundTrip_WithSemicolonInName()
    {
        var csv = Path.Combine(_root, "licenses.csv");
        LicenseJournal.Append(csv, E("WA-000001", "ТОВ \"Ромашка\"; бухгалтерія", new DateTime(2026, 12, 8)));
        LicenseJournal.Append(csv, E("WA-000002", "Іваненко Юрій", new DateTime(2026, 12, 9)));
        var all = LicenseJournal.Read(csv);
        Assert.Equal(2, all.Count);
        Assert.Equal("ТОВ \"Ромашка\"; бухгалтерія", all[0].Name);
        Assert.Equal(new DateTime(2027, 12, 9), all[1].UpdatesUntil);
        Assert.StartsWith("id;name;machineCode;issued;updatesUntil", File.ReadAllLines(csv)[0]);
    }

    [Fact]
    public void Journal_MissingFile_Empty() => Assert.Empty(LicenseJournal.Read(Path.Combine(_root, "none.csv")));

    [Fact]
    public void NextId_Sequence()
    {
        Assert.Equal("WA-000001", LicenseJournal.NextId(new JournalEntry[0]));
        Assert.Equal("WA-000008", LicenseJournal.NextId(new[] { E("WA-000007", "a", DateTime.Today), E("WA-000002", "b", DateTime.Today) }));
    }

    [Fact]
    public void RecentIssue_Within183Days()
    {
        var hit = LicenseJournal.RecentIssue(new[] { E("WA-000001", "Іваненко Юрій", new DateTime(2026, 7, 1)) }, " іваненко юрій ", new DateTime(2026, 12, 30));
        Assert.Equal("WA-000001", hit.Id);
    }

    [Fact]
    public void RecentIssue_After183Days_Null() =>
        Assert.Null(LicenseJournal.RecentIssue(new[] { E("WA-000001", "Іваненко Юрій", new DateTime(2026, 6, 1)) }, "Іваненко Юрій", new DateTime(2026, 12, 8)));

    [Fact]
    public void RecentIssue_LatestOfSeveral()
    {
        var hit = LicenseJournal.RecentIssue(new[] { E("WA-000001", "Ivan", new DateTime(2026, 9, 1)), E("WA-000005", "IVAN", new DateTime(2026, 11, 1)) }, "ivan", new DateTime(2026, 12, 8));
        Assert.Equal("WA-000005", hit.Id);
    }

    private static LicenseCheck Check(LicenseStatus s) => new LicenseCheck { Status = s };

    [Fact]
    public void ShouldInstall_InvalidFileNeverReplacesAWorkingLicense()
    {
        Assert.False(LicenseStore.ShouldInstall(Check(LicenseStatus.Valid), Check(LicenseStatus.OtherMachine)));
        Assert.False(LicenseStore.ShouldInstall(Check(LicenseStatus.Valid), Check(LicenseStatus.Malformed)));
        Assert.False(LicenseStore.ShouldInstall(Check(LicenseStatus.Valid), Check(LicenseStatus.UpdatesExpired)));
    }

    [Fact]
    public void ShouldInstall_ValidFileOrNoWorkingLicense()
    {
        Assert.True(LicenseStore.ShouldInstall(Check(LicenseStatus.Valid), Check(LicenseStatus.Valid)));
        Assert.True(LicenseStore.ShouldInstall(Check(LicenseStatus.None), Check(LicenseStatus.OtherMachine)));
        Assert.True(LicenseStore.ShouldInstall(Check(LicenseStatus.UpdatesExpired), Check(LicenseStatus.Valid)));
    }

    [Fact]
    public void Install_SameFileAsTarget_DoesNotThrow()
    {
        var src = Path.Combine(_root, "src.key");
        File.WriteAllText(src, "LICENSE");
        var target = LicenseStore.Install(src, AppData);
        Assert.Equal(target, LicenseStore.Install(target, AppData));
        Assert.Equal("LICENSE", File.ReadAllText(target));
    }
}
