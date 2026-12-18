using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

/// <summary>Findings built from facts the checks already collect (stage 1).</summary>
public class RulesBasicFindingsTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 18);
    static List<Finding> Eval(ScanResult s) => RuleScenarios.Eval(s, Now);

    static readonly string GoodAv = "[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]";

    static string Protection(string defender, string smartScreen = "null") =>
        "{\"section\":\"protection\",\"data\":{\"avProducts\":" + GoodAv + ",\"defender\":" + defender +
        ",\"exclusions\":{\"paths\":[],\"processes\":[],\"extensions\":[]},\"threats\":[],\"smartScreen\":" + smartScreen + "}}";

    static string Def(string mode, string realTime, string tamper) =>
        "{\"mode\":\"" + mode + "\",\"realTime\":" + realTime + ",\"tamperProtected\":" + tamper + ",\"signatureAgeDays\":0}";

    static string Firewall(params string[] profiles) =>
        "{\"section\":\"firewall\",\"data\":{\"profiles\":[" + string.Join(",", profiles) + "],\"thirdPartyFirewalls\":[],\"inboundAllowRules\":[]}}";

    static string Profile(string name, bool enabled, string inbound) =>
        "{\"name\":\"" + name + "\",\"enabled\":" + (enabled ? "true" : "false") + (inbound == null ? "" : ",\"defaultInbound\":\"" + inbound + "\"") + "}";

    static string License(bool domain) =>
        "{\"section\":\"license\",\"data\":{\"partOfDomain\":" + (domain ? "true" : "false") + ",\"products\":[],\"kmsRegistry\":[],\"ifeoHooks\":[],\"activatorFiles\":[],\"activatorTasks\":[],\"activatorServices\":[],\"defenderExclusions\":[],\"hostsBlocked\":[],\"repacks\":[]}}";

    [Fact]
    public void RealtimeOff_Warning()
    {
        var f = Eval(TestScan.Of(Protection(Def("Normal", "false", "true"))));
        Assert.Contains(f, x => x.Id == "prot.realtime.off" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(f, x => x.Id == "prot.ok");
    }

    [Fact]
    public void RealtimeOn_ProOkStays()
    {
        var f = Eval(TestScan.Of(Protection(Def("Normal", "true", "true"))));
        Assert.Contains(f, x => x.Id == "prot.ok");
        Assert.DoesNotContain(f, x => x.Id == "prot.realtime.off");
    }

    [Fact]
    public void TamperOff_Info()
    {
        var f = Eval(TestScan.Of(Protection(Def("Normal", "true", "false"))));
        Assert.Contains(f, x => x.Id == "prot.tamper.off" && x.Severity == Severity.Info);
    }

    [Fact]
    public void Defender_Passive_NoFindings()
    {
        var f = Eval(TestScan.Of(Protection(Def("Passive", "false", "false"))));
        Assert.DoesNotContain(f, x => x.Id == "prot.realtime.off");
        Assert.DoesNotContain(f, x => x.Id == "prot.tamper.off");
    }

    [Theory]
    [InlineData("\"Off\"", true)]
    [InlineData("\"Warn\"", false)]
    [InlineData("\"RequireAdmin\"", false)]
    public void SmartScreen_OnlyOffIsReported(string value, bool expected)
    {
        var f = Eval(TestScan.Of(Protection("null", value)));
        var x = f.FirstOrDefault(y => y.Id == "prot.smartscreen.off");
        Assert.Equal(expected, x != null);
        if (x != null) Assert.Equal(Severity.Info, x.Severity);
    }

    [Fact]
    public void FirewallDefaultAllow_Warning()
    {
        var f = Eval(TestScan.Of(Firewall(Profile("Private", true, "Allow"), Profile("Public", true, "Block"))));
        var x = Assert.Single(f, y => y.Id == "fw.inbound.allow");
        Assert.Equal(Severity.Warning, x.Severity);
        Assert.Contains("Private", x.Client.Title);
        Assert.DoesNotContain("Public", x.Client.Title);
    }

    [Fact]
    public void DisabledProfileWithAllow_NoFinding()
    {
        var f = Eval(TestScan.Of(Firewall(Profile("Public", false, "Allow"))));
        Assert.DoesNotContain(f, x => x.Id == "fw.inbound.allow");
    }

    [Fact]
    public void Domain_NoFirewallOrSmartScreenFinding()
    {
        string[] sections(bool domain) => domain
            ? new[] { License(true), Protection("null", "\"Off\""), Firewall(Profile("Private", true, "Allow")) }
            : new[] { Protection("null", "\"Off\""), Firewall(Profile("Private", true, "Allow")) };

        var inDomain = Eval(TestScan.Of(sections(true)));
        Assert.DoesNotContain(inDomain, x => x.Id == "fw.inbound.allow");
        Assert.DoesNotContain(inDomain, x => x.Id == "prot.smartscreen.off");

        var home = Eval(TestScan.Of(sections(false)));
        Assert.Contains(home, x => x.Id == "fw.inbound.allow");
        Assert.Contains(home, x => x.Id == "prot.smartscreen.off");
    }

    [Fact]
    public void MissingFacts_NoFindings()
    {
        var f = Eval(TestScan.Of(Protection("null", "null"), Firewall(Profile("Private", true, null))));
        foreach (var id in new[] { "prot.realtime.off", "prot.tamper.off", "prot.smartscreen.off", "fw.inbound.allow" })
            Assert.DoesNotContain(f, x => x.Id == id);
    }
}
