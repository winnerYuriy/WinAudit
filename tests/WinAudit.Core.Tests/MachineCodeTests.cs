using System;
using System.Linq;
using System.Text.RegularExpressions;
using WinAudit.Core;
using Xunit;

public class MachineCodeTests
{
    static HardwareComponents Pc(string uuid = "4C4C4544-0051-3510-8052-B4C04F4E5A32", string board = "PF2ABCDE",
                                 string disk = "S4EWNX0R123456", string mac = "00:1A:2B:3C:4D:5E") =>
        new HardwareComponents { SmbiosUuid = uuid, BoardSerial = board, DiskSerial = disk, MacAddress = mac };

    [Theory]
    [InlineData("To be filled by O.E.M.", true)]
    [InlineData("Default string", true)]
    [InlineData("None", true)]
    [InlineData("0", true)]
    [InlineData("   ", true)]
    [InlineData(null, true)]
    [InlineData("FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF", true)]
    [InlineData("00000000-0000-0000-0000-000000000000", true)]
    [InlineData("03000200-0400-0500-0006-000700080009", true)]
    [InlineData("System Serial Number", true)]
    [InlineData("4C4C4544-0051-3510-8052-B4C04F4E5A32", false)]
    [InlineData("PF2ABCDE", false)]
    public void Placeholder_Values(string value, bool placeholder) =>
        Assert.Equal(placeholder, HardwareId.IsPlaceholder(value));

    [Fact]
    public void Hashes_AreStableAndCaseInsensitive()
    {
        var a = HardwareId.Hashes(Pc());
        var b = HardwareId.Hashes(Pc(uuid: " 4c4c4544-0051-3510-8052-b4c04f4e5a32 ", board: "pf2abcde", disk: "  S4EWNX0R 123456"));
        Assert.Equal(3, a.Length);
        Assert.All(a, h => Assert.Equal(8, h.Length));
        for (int i = 0; i < 3; i++) Assert.Equal(a[i], b[i]);
    }

    [Fact]
    public void Hashes_PlaceholderReplacedByMac()
    {
        var real = HardwareId.Hashes(Pc());
        var withMac = HardwareId.Hashes(Pc(board: "Default string"));
        Assert.Equal(real[0], withMac[0]);
        Assert.Equal(real[2], withMac[2]);
        Assert.NotEqual(real[1], withMac[1]);
        Assert.Equal(3, withMac.Select(Convert.ToBase64String).Distinct().Count());
    }

    [Fact]
    public void Hashes_TwoPlaceholders_StillThreeDistinct()
    {
        var h = HardwareId.Hashes(Pc(board: "To be filled by O.E.M.", disk: ""));
        Assert.Equal(3, h.Select(Convert.ToBase64String).Distinct().Count());
        Assert.Equal(h, HardwareId.Hashes(Pc(board: "Default string", disk: null)));
    }

    [Fact]
    public void Hashes_LessThanTwoReal_Throws() =>
        Assert.Throws<InvalidOperationException>(() => HardwareId.Hashes(Pc(board: "None", disk: "", mac: null)));

    [Fact]
    public void MachineCode_RoundTrip()
    {
        var h = HardwareId.Hashes(Pc());
        var code = MachineCode.Format(h);
        Assert.True(MachineCode.TryParse(code, out var parsed, out var error), error);
        for (int i = 0; i < 3; i++) Assert.Equal(h[i], parsed[i]);
    }

    [Fact]
    public void MachineCode_LowerCaseAndConfusables_Parse()
    {
        var h = HardwareId.Hashes(Pc());
        var code = MachineCode.Format(h);
        var messy = code.ToLowerInvariant().Replace("-", "").Replace('0', 'o').Replace('1', 'l');
        messy = "wa1" + messy.Substring(3);
        Assert.True(MachineCode.TryParse(messy, out var parsed, out var error), error);
        Assert.Equal(h[1], parsed[1]);
    }

    [Fact]
    public void MachineCode_Typo_RejectedByChecksum()
    {
        var code = MachineCode.Format(HardwareId.Hashes(Pc()));
        var i = code.Length - 9;
        var typo = code.Substring(0, i) + (code[i] == 'A' ? 'B' : 'A') + code.Substring(i + 1);
        Assert.False(MachineCode.TryParse(typo, out _, out var error));
        Assert.Contains("Код", error);
    }

    [Fact]
    public void MachineCode_Format_MatchesPattern() =>
        Assert.Matches(new Regex("^WA1(-[0-9A-HJKMNP-TV-Z]{1,5})+$"), MachineCode.Format(HardwareId.Hashes(Pc())));
}
