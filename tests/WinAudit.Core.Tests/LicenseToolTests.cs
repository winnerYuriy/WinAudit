using System;
using System.IO;
using System.Linq;
using WinAudit.Core;
using WinAudit.LicenseTool;
using Xunit;

public class LicenseToolTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "wa-tool-" + Guid.NewGuid().ToString("N"));
    string Keys => Path.Combine(_root, "keys");
    static readonly DateTime Today = new DateTime(2026, 12, 8);
    static readonly byte[][] Hw = HardwareId.Hashes(new HardwareComponents { SmbiosUuid = "4C4C4544-0051-3510-8052-B4C04F4E5A32", BoardSerial = "PF2ABCDE", DiskSerial = "S4EW", MacAddress = "00:1A:2B:3C:4D:5E" });
    static readonly string Code = MachineCode.Format(Hw);

    public LicenseToolTests() { Directory.CreateDirectory(_root); }
    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    int Run(out string output, DateTime? today = null, params string[] args)
    {
        var w = new StringWriter();
        var code = Commands.Run(args, w, today ?? Today);
        output = w.ToString();
        return code;
    }

    void Keygen() => Assert.Equal(0, Run(out _, null, "keygen", "--keys", Keys));

    string Issue(string name = "Іваненко Юрій", DateTime? today = null, params string[] extra)
    {
        var file = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".key");
        var args = new[] { "issue", "--keys", Keys, "--name", name, "--code", Code, "--out", file }.Concat(extra).ToArray();
        Assert.Equal(0, Run(out var o, today, args));
        return file;
    }

    [Fact]
    public void Keygen_WritesFiles_RefusesSecondRun()
    {
        Assert.Equal(0, Run(out var o, null, "keygen", "--keys", Keys));
        foreach (var f in new[] { "signing.json", "content.key", "public.txt" }) Assert.True(File.Exists(Path.Combine(Keys, f)), f);
        Assert.Contains(File.ReadAllText(Path.Combine(Keys, "public.txt")).Trim(), o);
        Assert.Contains("резервну копію", o);
        Assert.NotEqual(0, Run(out _, null, "keygen", "--keys", Keys));
    }

    [Fact]
    public void Issue_ProducesLicenseValidatorAccepts()
    {
        Keygen();
        var c = LicenseValidator.Validate(File.ReadAllText(Issue()), Hw, Today, File.ReadAllText(Path.Combine(Keys, "public.txt")).Trim(), new string[0]);
        Assert.Equal(LicenseStatus.Valid, c.Status);
        Assert.Equal(Convert.FromBase64String(File.ReadAllText(Path.Combine(Keys, "content.key")).Trim()), c.ContentKey);
        Assert.Equal("WA-000001", c.Data.Id);
        Assert.Single(LicenseJournal.Read(Path.Combine(Keys, "licenses.csv")));
    }

    [Fact]
    public void Issue_DefaultUpdatesOneYear()
    {
        Keygen();
        var c = LicenseValidator.Validate(File.ReadAllText(Issue()), Hw, Today, File.ReadAllText(Path.Combine(Keys, "public.txt")).Trim(), new string[0]);
        Assert.Equal(new DateTime(2027, 12, 8), c.Data.UpdatesUntil);
    }

    [Fact]
    public void Issue_SecondWithin6Months_Exit3_ForceWorks()
    {
        Keygen();
        Issue();
        var file = Path.Combine(_root, "second.key");
        Assert.Equal(3, Run(out var o, Today.AddDays(30), "issue", "--keys", Keys, "--name", "Іваненко Юрій", "--code", Code, "--out", file));
        Assert.Contains("Перевидача — раз на 6 місяців", o);
        Assert.False(File.Exists(file));
        Issue(today: Today.AddDays(30), extra: "--force");
        Assert.Equal(2, LicenseJournal.Read(Path.Combine(Keys, "licenses.csv")).Count);
    }

    [Theory]
    [InlineData(">Yuri Marchenko")]
    [InlineData("<Іван Петренко>")]
    [InlineData("Іван \"Петренко")]
    [InlineData("Іван|Петренко")]
    public void Issue_NameWithMarkupCharacters_Exit2(string name)
    {
        Keygen();
        var file = Path.Combine(_root, "x.key");
        Assert.Equal(2, Run(out var o, null, "issue", "--keys", Keys, "--name", name, "--code", Code, "--out", file));
        Assert.Contains("Ім'я", o);
        Assert.False(File.Exists(file));
        Assert.Empty(LicenseJournal.Read(Path.Combine(Keys, "licenses.csv")));
    }

    [Fact]
    public void Issue_NameWithApostropheAndDot_Accepted() { Keygen(); Issue("О'Брайєн Дж. Петрович-Коваль"); }

    [Fact]
    public void Issue_BadCode_Exit2()
    {
        Keygen();
        Assert.Equal(2, Run(out var o, null, "issue", "--keys", Keys, "--name", "X", "--code", "WA1-ZZZZZ"));
        Assert.Contains("Код", o);
    }

    [Fact]
    public void Pack_ThenOpen_ReturnsGuide()
    {
        Keygen();
        var src = Path.Combine(_root, "guides");
        Directory.CreateDirectory(Path.Combine(src, "uk"));
        Directory.CreateDirectory(Path.Combine(src, "en"));
        File.WriteAllText(Path.Combine(src, "uk", "net.smb1.md"), "## Що це означає\nТекст");
        File.WriteAllText(Path.Combine(src, "en", "net.smb1.md"), "## What this means\nText");
        File.WriteAllText(Path.Combine(src, "README.md"), "шаблон");
        var outFile = Path.Combine(_root, "remediations.bin");
        Assert.Equal(0, Run(out var o, null, "pack", "--src", src, "--out", outFile, "--keys", Keys));
        var pack = RemediationPack.Open(File.ReadAllBytes(outFile), Convert.FromBase64String(File.ReadAllText(Path.Combine(Keys, "content.key")).Trim()));
        Assert.Equal(2, pack.Count);
        Assert.Contains("Текст", pack.Get("uk", "net.smb1"));
        Assert.Contains("Text", pack.Get("en", "net.smb1"));
        Assert.Contains("uk: 1, en: 1", o);
    }

    [Fact]
    public void Pack_WithoutEnglish_PacksUkrainianOnly()
    {
        Keygen();
        var src = Path.Combine(_root, "guides");
        Directory.CreateDirectory(Path.Combine(src, "uk"));
        File.WriteAllText(Path.Combine(src, "uk", "net.smb1.md"), "## Що це означає\nТекст");
        var outFile = Path.Combine(_root, "remediations.bin");
        Assert.Equal(0, Run(out var o, null, "pack", "--src", src, "--out", outFile, "--keys", Keys));
        var pack = RemediationPack.Open(File.ReadAllBytes(outFile), Convert.FromBase64String(File.ReadAllText(Path.Combine(Keys, "content.key")).Trim()));
        Assert.Equal(1, pack.Count);
        Assert.Null(pack.Get("en", "net.smb1"));
        Assert.Contains("uk: 1, en: 0", o);
    }

    [Fact]
    public void Pack_NoKey_NoFile_Exit0()
    {
        var src = Path.Combine(_root, "guides");
        Directory.CreateDirectory(src);
        var outFile = Path.Combine(_root, "remediations.bin");
        Assert.Equal(0, Run(out var o, null, "pack", "--src", src, "--out", outFile, "--keys", Path.Combine(_root, "nokeys")));
        Assert.Contains("Ключ вмісту не задано", o);
        Assert.False(File.Exists(outFile));
    }
}
