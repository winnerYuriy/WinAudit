using System;
using System.Security.Cryptography;
using System.Text;
using WinAudit.Core;
using Xunit;

public class VersionTableTests
{
    internal static readonly ECParameters Signer = LicenseIssuer.NewKeyPair();
    internal static readonly string PublicKey = LicenseIssuer.PublicKeyText(Signer);

    internal static string Sign(string payloadJson, ECParameters? key = null)
    {
        var bytes = Encoding.UTF8.GetBytes(payloadJson);
        byte[] sig;
        using (var ec = ECDsa.Create(key ?? Signer)) sig = ec.SignData(bytes, HashAlgorithmName.SHA256);
        return "{\"payload\":\"" + Convert.ToBase64String(bytes) + "\",\"signature\":\"" + Convert.ToBase64String(sig) + "\"}";
    }

    internal const string Sample = "{\"generated\":\"2026-12-11T03:17:00Z\",\"programs\":[" +
        "{\"id\":\"chrome\",\"name\":\"Google Chrome\",\"match\":\"^Google Chrome$\",\"publisher\":\"Google\",\"category\":\"browser\"," +
        "\"latest\":\"143.0.7499.40\",\"latestSince\":\"2026-12-02\"}," +
        "{\"id\":\"winrar\",\"name\":\"WinRAR\",\"match\":\"^WinRAR\",\"category\":\"archiver\",\"latest\":\"7.23\",\"latestSince\":\"2026-11-20\"," +
        "\"minSafe\":{\"version\":\"7.13\",\"cve\":\"CVE-2025-8088\",\"note\":{\"uk\":\"Підміна шляху\",\"en\":\"Path traversal\"}}," +
        "\"outdatedAfterDays\":20,\"parts\":2}," +
        "{\"id\":\"skype\",\"name\":\"Skype\",\"match\":\"^Skype\",\"category\":\"messenger\",\"endOfLife\":\"2025-05-05\",\"outdatedSeverity\":\"warning\"}]}";

    [Fact]
    public void Parse_StripsSuffixes()
    {
        Assert.Equal(new[] { 6, 2, 11 }, VersionNumber.Parse("6.2.11 (52286)"));
        Assert.Equal(new[] { 1, 2 }, VersionNumber.Parse("v1.2"));
        Assert.Equal(new[] { 9, 0, 4 }, VersionNumber.Parse("ad 9.0.4"));
        Assert.Null(VersionNumber.Parse("dev"));
        Assert.Null(VersionNumber.Parse("abc"));
        Assert.Null(VersionNumber.Parse(""));
        Assert.Null(VersionNumber.Parse(null));
    }

    [Fact]
    public void Compare_PadsZeros()
    {
        Assert.Equal(0, VersionNumber.Compare("24.09", "24.9.0"));
        Assert.True(VersionNumber.Compare("7.13", "7.2") > 0);
        Assert.True(VersionNumber.Compare("7.01", "7.13") < 0);
        Assert.Equal(0, VersionNumber.Compare("6.3.11.60501", "6.3.11 (60501)", 3));
        Assert.Null(VersionNumber.Compare("x", "1"));
    }

    [Fact]
    public void Load_ValidFile_ReadsPrograms()
    {
        var r = VersionTable.Load(Sign(Sample), PublicKey);
        Assert.Null(r.Error);
        var t = r.Table;
        Assert.Equal(new DateTime(2026, 12, 11, 3, 17, 0, DateTimeKind.Utc), t.Generated);
        Assert.Equal(3, t.Programs.Count);
        var chrome = t.Programs[0];
        Assert.Equal("chrome", chrome.Id);
        Assert.Equal("Google", chrome.Publisher);
        Assert.Equal(Severity.Warning, chrome.OutdatedSeverity);
        Assert.Equal(14, chrome.OutdatedAfterDays);
        Assert.Equal(new DateTime(2026, 12, 2), chrome.LatestSince);
        var rar = t.Programs[1];
        Assert.Equal("7.13", rar.MinSafe);
        Assert.Equal("CVE-2025-8088", rar.MinSafeCve);
        Assert.Equal("Path traversal", rar.MinSafeNote["en"]);
        Assert.Equal(Severity.Info, rar.OutdatedSeverity);
        Assert.Equal(20, rar.OutdatedAfterDays);
        Assert.Equal(2, rar.Parts);
        Assert.Equal(new DateTime(2025, 5, 5), t.Programs[2].EndOfLife);
        Assert.Null(t.Programs[2].Latest);
    }

    [Fact]
    public void Load_TamperedPayload_SignatureError()
    {
        var file = Sign(Sample);
        var d = (System.Collections.Generic.Dictionary<string, object>)Json.Parse(file);
        var bytes = Convert.FromBase64String((string)d["payload"]);
        bytes[bytes.Length - 3] ^= 1;
        var tampered = "{\"payload\":\"" + Convert.ToBase64String(bytes) + "\",\"signature\":\"" + d["signature"] + "\"}";
        Assert.Equal("signature", VersionTable.Load(tampered, PublicKey).Error);
        var other = LicenseIssuer.NewKeyPair();
        Assert.Equal("signature", VersionTable.Load(Sign(Sample, other), PublicKey).Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html><body>Login</body></html>")]
    [InlineData("{\"payload\":\"!!\",\"signature\":\"AA==\"}")]
    [InlineData("{\"signature\":\"AA==\"}")]
    public void Load_BrokenBase64OrEmpty_FormatError(string text)
    {
        var r = VersionTable.Load(text, PublicKey);
        Assert.Equal("format", r.Error);
        Assert.Null(r.Table);
    }

    [Theory]
    [InlineData("{\"programs\":5}")]
    [InlineData("{\"generated\":\"bad\",\"programs\":[]}")]
    [InlineData("{\"generated\":\"2026-12-11T03:17:00Z\",\"programs\":[{\"name\":\"no id\"}]}")]
    [InlineData("[1,2]")]
    public void Load_SignedButMalformed_FormatError(string payload)
    {
        Assert.Equal("format", VersionTable.Load(Sign(payload), PublicKey).Error);
    }

    [Fact]
    public void Load_EmptyKey_NotConfigured()
    {
        Assert.Equal("notConfigured", VersionTable.Load(Sign(Sample), "").Error);
        Assert.Equal("notConfigured", VersionTable.Load(Sign(Sample), null).Error);
    }

    /// <summary>TEST-ONLY public key; the matching secret is in site/test/versions.test.js, which signed the fixture.</summary>
    const string NodeTestPublicKey = "YFT1sO5568HBsSSnyD9hd8HcBf1B5W6imhRxAB7C2zcNe1zefxfOgObamhEd+9a1FAemnNSUZAjuj17W4kpQ7Q==";

    [Fact]
    public void Load_NodeSignedFixture_Verifies()
    {
        var text = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "versions-node.json"));
        var r = VersionTable.Load(text, NodeTestPublicKey);
        Assert.Null(r.Error);
        Assert.Equal(25, r.Table.Programs.Count);
        var rar = r.Table.Programs.Find(p => p.Id == "winrar");
        Assert.Equal("7.23.0", rar.Latest);
        Assert.Equal("7.13", rar.MinSafe);
        Assert.Equal(new DateTime(2026, 12, 11), rar.LatestSince);
        Assert.Equal(Severity.Warning, r.Table.Programs.Find(p => p.Id == "chrome").OutdatedSeverity);
        Assert.Equal(30, r.Table.Programs.Find(p => p.Id == "chrome").OutdatedAfterDays);
        Assert.Equal(new DateTime(2025, 5, 5), r.Table.Programs.Find(p => p.Id == "skype").EndOfLife);
        foreach (var p in r.Table.Programs) new System.Text.RegularExpressions.Regex(p.Match);
        Assert.Equal("signature", VersionTable.Load(text, PublicKey).Error);
    }

    [Fact]
    public void Keys_PublicKeyOfTheBuildIsConfigured()
    {
        Assert.True(VersionTable.KeyUsable(VersionKeys.PublicKey), "VersionKeys.PublicKey is empty or not a P-256 public key");
        Assert.NotEqual(NodeTestPublicKey, VersionKeys.PublicKey);
    }

    [Fact]
    public void Keys_UrlIsTheSite()
    {
        Assert.Equal("https://winaudit.pages.dev/versions.json", VersionKeys.Url);
    }
}
