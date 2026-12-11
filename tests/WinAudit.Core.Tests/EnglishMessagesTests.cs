using System;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

/// <summary>License, product, OS and command-line messages in English.</summary>
public class EnglishMessagesTests
{
    static readonly Regex Cyrillic = new Regex("[Ѐ-ӿ]");
    static void NoCyrillic(string s) => Assert.False(Cyrillic.IsMatch(s ?? ""), s);

    static readonly ECParameters Signer = LicenseIssuer.NewKeyPair();
    static readonly string PublicKey = LicenseIssuer.PublicKeyText(Signer);
    static readonly HardwareComponents Pc = new HardwareComponents { SmbiosUuid = "4C4C4544-0051-3510-8052-B4C04F4E5A32", BoardSerial = "PF2ABCDE", DiskSerial = "S4EWNX0R123456", MacAddress = "00:1A:2B:3C:4D:5E" };
    static readonly byte[][] Hw = HardwareId.Hashes(Pc);
    static readonly byte[][] OtherHw = HardwareId.Hashes(new HardwareComponents { SmbiosUuid = "11111111-2222-3333-4444-555555555555", BoardSerial = "ZZ9OTHER1", DiskSerial = "WDOTHER123456", MacAddress = "00:AA:BB:CC:DD:EE" });

    static string Issue(ECParameters key) =>
        LicenseIssuer.Issue("WA-000001", "John Smith", new DateTime(2026, 12, 8), new DateTime(2027, 12, 8), Hw, SecretBox.NewKey(), key);

    static LicenseCheck En(string text, byte[][] hw = null, DateTime? build = null, string pub = "default", string[] revoked = null) =>
        LicenseValidator.Validate(text, hw ?? Hw, build ?? new DateTime(2027, 1, 15), pub == "default" ? PublicKey : pub, revoked ?? new string[0], "en");

    [Fact]
    public void Contacts_English()
    {
        var c = ProductInfo.Contacts("en");
        Assert.Contains("t.me/WinAuditProBot", c);
        Assert.Contains("winaudit.pages.dev/en/", c);
        Assert.Contains("t.me/WinAuditProBot?start=en", c);
        NoCyrillic(c);
        Assert.Equal(ProductInfo.PurchaseContacts, ProductInfo.Contacts("uk"));
    }

    [Fact]
    public void License_Valid_English()
    {
        var c = En(Issue(Signer));
        Assert.Equal(LicenseStatus.Valid, c.Status);
        Assert.Equal("WinAudit Pro, lifetime license\nOwner: John Smith\nFree updates until 8 Dec 2027", c.Message);
    }

    [Fact]
    public void License_Failures_English()
    {
        var good = Issue(Signer);
        foreach (var c in new[]
        {
            En(good, pub: null),
            En("garbage"),
            En(Issue(LicenseIssuer.NewKeyPair())),
            En(good, revoked: new[] { "WA-000001" }),
            En(good, hw: OtherHw),
            En(good, build: new DateTime(2028, 1, 1)),
        })
        {
            Assert.NotEqual(LicenseStatus.Valid, c.Status);
            Assert.False(string.IsNullOrWhiteSpace(c.Message));
            NoCyrillic(c.Message);
        }
        Assert.Contains("8 Dec 2027", En(good, build: new DateTime(2028, 1, 1)).Message);
        Assert.Equal(LicenseStatus.OtherMachine, En(good, hw: OtherHw).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SettingsHint_English(bool pro)
    {
        var h = LicenseHelp.SettingsHint(pro, pro ? @"C:\x\license.key" : null, "en");
        NoCyrillic(h);
        Assert.Contains(ProductInfo.Contacts("en"), h);
        if (pro) Assert.Contains("“" + Texts.Get("en", "settings.license.load") + "”", h);
    }

    [Fact]
    public void OsGuard_English()
    {
        NoCyrillic(OsGuard.Message("en"));
        Assert.Equal(OsGuard.UnsupportedMessage, OsGuard.Message("uk"));
    }

    [Fact]
    public void CommandLine_UsageAndErrors_English()
    {
        NoCyrillic(CommandLine.UsageIn("en"));
        Assert.Contains("/out:<folder>", CommandLine.UsageIn("en"));
        Assert.Equal(CommandLine.Usage, CommandLine.UsageIn("uk"));
        foreach (var args in new[] { new[] { "/scan:foo", "/lang:en" }, new[] { "/report:pdf" }, new[] { "/bogus" }, new[] { "/updates:x" }, new[] { "/lang:fr" }, new[] { "/scan:," } })
        {
            var a = CommandLine.Parse(args);
            Assert.NotNull(a.Error);
            NoCyrillic(a.ErrorIn("en"));
            Assert.Equal(a.Error, a.ErrorIn("uk"));
        }
        Assert.Contains("foo", CommandLine.Parse(new[] { "/scan:foo" }).ErrorIn("en"));
    }

    [Fact]
    public void ReportsLocation_English()
    {
        var missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wa-missing-" + Guid.NewGuid().ToString("N"));
        var msg = ReportsLocation.Problem(missing, "en");
        NoCyrillic(msg);
        Assert.Contains(missing, msg);
        Assert.Contains(Texts.Get("en", "ui.main.settings"), msg);
        Assert.Equal(ReportsLocation.Problem(missing), ReportsLocation.Problem(missing, "uk"));
        Assert.Contains("«⚙ Налаштування»", ReportsLocation.Problem(missing, "uk"));
    }
}
