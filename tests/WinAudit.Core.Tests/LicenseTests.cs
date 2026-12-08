using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using WinAudit.Core;
using Xunit;

public class LicenseTests
{
    static readonly ECParameters Signer = LicenseIssuer.NewKeyPair();
    static readonly string PublicKey = LicenseIssuer.PublicKeyText(Signer);
    static readonly byte[] ContentKey = SecretBox.NewKey();
    static readonly DateTime Issued = new DateTime(2026, 12, 8);
    static readonly DateTime Until = new DateTime(2027, 12, 8);
    static readonly string[] NoRevoked = new string[0];

    static HardwareComponents Pc(string disk = "S4EWNX0R123456", string board = "PF2ABCDE") =>
        new HardwareComponents { SmbiosUuid = "4C4C4544-0051-3510-8052-B4C04F4E5A32", BoardSerial = board, DiskSerial = disk, MacAddress = "00:1A:2B:3C:4D:5E" };

    static readonly byte[][] Hw = HardwareId.Hashes(Pc());

    static string Issue(ECParameters? key = null) =>
        LicenseIssuer.Issue("WA-000001", "Іваненко Юрій", Issued, Until, Hw, ContentKey, key ?? Signer);

    static LicenseCheck Check(string text, byte[][] hw = null, DateTime? build = null, string pub = null, string[] revoked = null) =>
        LicenseValidator.Validate(text, hw ?? Hw, build ?? new DateTime(2027, 1, 15), pub ?? PublicKey, revoked ?? NoRevoked);

    [Fact]
    public void Valid_ReturnsProAndContentKey()
    {
        var c = Check(Issue());
        Assert.Equal(LicenseStatus.Valid, c.Status);
        Assert.True(c.IsPro);
        Assert.Equal(ContentKey, c.ContentKey);
        Assert.Equal("Іваненко Юрій", c.Data.Name);
        Assert.Equal("WA-000001", c.Data.Id);
        Assert.Equal(Until, c.Data.UpdatesUntil);
    }

    [Fact]
    public void Message_Valid_NamesUserAndDate() =>
        Assert.Equal("WinAudit Pro, ліцензія безстрокова\nВласник: Іваненко Юрій\nБезкоштовні оновлення до 08.12.2027", Check(Issue()).Message);

    [Fact]
    public void TamperedName_BadSignature()
    {
        var lines = Issue().Split(new[] { "\r\n" }, StringSplitOptions.None);
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(lines[1])).Replace("Іваненко Юрій", "Петренко Петро");
        lines[1] = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var c = Check(string.Join("\r\n", lines));
        Assert.Equal(LicenseStatus.BadSignature, c.Status);
        Assert.Equal("Ліцензія недійсна: файл змінено.", c.Message);
        Assert.Null(c.ContentKey);
    }

    [Fact]
    public void OtherSignerKey_BadSignature() =>
        Assert.Equal(LicenseStatus.BadSignature, Check(Issue(LicenseIssuer.NewKeyPair())).Status);

    [Fact]
    public void TwoOfThreeMatch_Valid()
    {
        var c = Check(Issue(), HardwareId.Hashes(Pc(disk: "NEWSSD999")));
        Assert.Equal(LicenseStatus.Valid, c.Status);
        Assert.Equal(ContentKey, c.ContentKey);
    }

    [Fact]
    public void OneOfThreeMatch_OtherMachine()
    {
        var c = Check(Issue(), HardwareId.Hashes(Pc(disk: "NEWSSD999", board: "OTHERBOARD")));
        Assert.Equal(LicenseStatus.OtherMachine, c.Status);
        Assert.Equal("Ліцензія видана для іншого комп'ютера.", c.Message);
        Assert.Null(c.ContentKey);
    }

    [Fact]
    public void BuildAfterUpdates_UpdatesExpired_MessageHasDate()
    {
        var c = Check(Issue(), build: new DateTime(2027, 12, 9));
        Assert.Equal(LicenseStatus.UpdatesExpired, c.Status);
        Assert.False(c.IsPro);
        Assert.Null(c.ContentKey);
        Assert.NotNull(c.Data);
        Assert.Equal("Ця версія вийшла після закінчення оновлень (до 08.12.2027). Продовжіть оновлення або використовуйте версію, випущену до цієї дати.", c.Message);
    }

    [Fact]
    public void BuildOnLastDay_Valid() =>
        Assert.Equal(LicenseStatus.Valid, Check(Issue(), build: new DateTime(2027, 12, 8, 23, 0, 0)).Status);

    [Fact]
    public void Revoked()
    {
        var c = Check(Issue(), revoked: new[] { "WA-000001" });
        Assert.Equal(LicenseStatus.Revoked, c.Status);
        Assert.Equal("Ліцензію відкликано.", c.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("-----BEGIN WINAUDIT LICENSE-----\r\n!!!\r\n???\r\n-----END WINAUDIT LICENSE-----")]
    [InlineData(null)]
    public void Garbage_Malformed(string text)
    {
        var c = Check(text);
        Assert.Equal(LicenseStatus.Malformed, c.Status);
        Assert.Equal("Файл пошкоджений або це не ліцензія WinAudit.", c.Message);
    }

    [Fact]
    public void EmptyPublicKey_NotConfigured()
    {
        var c = Check(Issue(), pub: "");
        Assert.Equal(LicenseStatus.NotConfigured, c.Status);
        Assert.Equal("Ліцензування в цій версії ще не налаштовано.", c.Message);
    }

    [Fact]
    public void CrLfAndSurroundingText_Parses()
    {
        var text = "Добрий день! Ваша ліцензія:\n\n" + Issue().Replace("\r\n", "  \n") + "  \n\nДякуємо за покупку.\n";
        Assert.Equal(LicenseStatus.Valid, Check(text).Status);
    }

    [Fact]
    public void LicenseFile_DoesNotContainRawHashes()
    {
        var lines = Issue().Split(new[] { "\r\n" }, StringSplitOptions.None);
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(lines[1]));
        foreach (var h in Hw) Assert.DoesNotContain(Convert.ToBase64String(h), json);
        Assert.Contains("\"updatesUntil\":\"2027-12-08\"", json);
    }

    [Fact]
    public void EmbeddedPublicKey_IsTheOwnersKey()
    {
        Assert.Equal("6eS6b9VI4aPyMC4/rjMBe4KIrsTOrT3eZaNj6/bUCywNp22AnvAsCWtkd13L2QMPStspfbi8xCXIiK84b2s00w==", LicenseKeys.PublicKey);
        Assert.Equal(64, Convert.FromBase64String(LicenseKeys.PublicKey).Length);
    }

    [Fact]
    public void EmbeddedPublicKey_RejectsLicenseSignedWithAnotherKey() =>
        Assert.Equal(LicenseStatus.BadSignature, Check(Issue(), pub: LicenseKeys.PublicKey).Status);
}
