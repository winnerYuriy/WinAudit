using System;
using System.Collections.Generic;
using WinAudit.Core;
using Xunit;

public class VersionChooserTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
    static readonly string Key = VersionTableTests.PublicKey;

    static string Table(DateTime generated) =>
        VersionTableTests.Sign("{\"generated\":\"" + generated.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") + "\",\"programs\":[]}");

    static readonly string Embedded = Table(new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Policy_LiteNeverAllowed() =>
        Assert.False(OnlineVersionPolicy.Allowed(false, true, new HashSet<string> { "software" }));

    [Fact]
    public void Policy_ProWithoutSetting_NotAllowed() =>
        Assert.False(OnlineVersionPolicy.Allowed(true, false, new HashSet<string> { "software" }));

    [Fact]
    public void Policy_ProWithoutSoftwareSection_NotAllowed() =>
        Assert.False(OnlineVersionPolicy.Allowed(true, true, new HashSet<string> { "network", "browsers" }));

    [Fact]
    public void Policy_ProSettingSoftware_Allowed() =>
        Assert.True(OnlineVersionPolicy.Allowed(true, true, new HashSet<string> { "software" }));

    [Fact]
    public void Choose_NoFetch_UsesEmbedded()
    {
        var c = VersionTableChooser.Choose(Embedded, null, Key, Now);
        Assert.Equal("embedded", c.Source);
        Assert.Null(c.Reason);
        Assert.Equal(new DateTime(2026, 12, 1, 3, 0, 0), c.Generated);
        Assert.NotNull(c.Table);
    }

    [Fact]
    public void Choose_ValidNewerOnline_UsesOnline()
    {
        int calls = 0;
        var c = VersionTableChooser.Choose(Embedded, () => { calls++; return Table(Now.AddHours(-9)); }, Key, Now);
        Assert.Equal(1, calls);
        Assert.Equal("online", c.Source);
        Assert.Null(c.Reason);
        Assert.Equal(Now.AddHours(-9), c.Generated);
    }

    [Fact]
    public void Choose_OnlineOlder_FallsBack()
    {
        var c = VersionTableChooser.Choose(Embedded, () => Table(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)), Key, Now);
        Assert.Equal("embedded", c.Source);
        Assert.Equal("older", c.Reason);
    }

    [Fact]
    public void Choose_OnlineFuture_FallsBack()
    {
        var c = VersionTableChooser.Choose(Embedded, () => Table(Now.AddDays(2)), Key, Now);
        Assert.Equal("embedded", c.Source);
        Assert.Equal("future", c.Reason);
        var ok = VersionTableChooser.Choose(Embedded, () => Table(Now.AddHours(12)), Key, Now);
        Assert.Equal("online", ok.Source);
    }

    [Fact]
    public void Choose_FetchThrows_FallsBack()
    {
        var c = VersionTableChooser.Choose(Embedded, () => throw new System.Net.WebException("timeout"), Key, Now);
        Assert.Equal("embedded", c.Source);
        Assert.Equal("network", c.Reason);
    }

    [Fact]
    public void Choose_HtmlInsteadOfJson_FallsBack()
    {
        var c = VersionTableChooser.Choose(Embedded, () => "<html><body>Sign in to Wi-Fi</body></html>", Key, Now);
        Assert.Equal("embedded", c.Source);
        Assert.Equal("format", c.Reason);
    }

    [Fact]
    public void Choose_BadOnlineSignature_FallsBack()
    {
        var forged = VersionTableTests.Sign("{\"generated\":\"2026-12-11T05:00:00Z\",\"programs\":[]}", LicenseIssuer.NewKeyPair());
        Assert.Equal("signature", VersionTableChooser.Choose(Embedded, () => forged, Key, Now).Reason);
    }

    [Fact]
    public void Choose_NoEmbedded_OnlineAccepted()
    {
        var c = VersionTableChooser.Choose(null, () => Table(Now.AddHours(-1)), Key, Now);
        Assert.Equal("online", c.Source);
    }

    [Fact]
    public void Choose_NoEmbeddedAndNoOnline_None()
    {
        var c = VersionTableChooser.Choose(null, null, Key, Now);
        Assert.Equal("none", c.Source);
        Assert.Null(c.Table);
        Assert.Null(c.Generated);
    }

    [Fact]
    public void Choose_EmptyKey_NoneNotConfigured()
    {
        int calls = 0;
        var c = VersionTableChooser.Choose(Embedded, () => { calls++; return Embedded; }, "", Now);
        Assert.Equal("none", c.Source);
        Assert.Equal("notConfigured", c.Reason);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("AAAA")]
    public void Choose_MalformedPublicKey_NoneNoCrash(string key)
    {
        var c = VersionTableChooser.Choose(Embedded, () => Embedded, key, Now);
        Assert.Equal("none", c.Source);
        Assert.Equal("notConfigured", c.Reason);
    }

    [Fact]
    public void ScanJson_HasVersionTable()
    {
        var scan = new ScanResult { MachineName = "PC", StartedAt = new DateTime(2026, 12, 11) };
        Assert.DoesNotContain("versionTable", Json.Serialize(scan));
        scan.Versions = VersionTableChooser.Choose(Embedded, () => Table(Now.AddHours(-1)), Key, Now);
        var json = Json.Serialize(scan);
        Assert.Contains("\"versionTable\":{\"source\":\"online\",\"generated\":\"2026-12-11T11:00:00\"", json);
    }
}
