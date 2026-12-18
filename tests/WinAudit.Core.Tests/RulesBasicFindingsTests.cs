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

    // ---------- informational findings (task 2) ----------
    static readonly string[] InfoIds =
    {
        "acc.uac.noSecureDesktop", "sys.autorun.open", "sys.tpm.missing", "sys.lsa.off",
        "net.smbSigning.off", "net.remoteServices.running", "acc.stale",
    };

    static string System(string extra) => "{\"section\":\"system\",\"data\":{" + extra + "}}";
    static string Network(string extra) => "{\"section\":\"network\",\"data\":{" + extra + "}}";
    static string Accounts(string uac, string users = "[]") =>
        "{\"section\":\"accounts\",\"data\":{\"uac\":" + uac + ",\"users\":" + users + "}}";
    static string User(string name, bool enabled, string lastLogon) =>
        "{\"name\":\"" + name + "\",\"enabled\":" + (enabled ? "true" : "false") + ",\"isAdmin\":false,\"passwordRequired\":true,\"lastLogon\":" + (lastLogon == null ? "null" : "\"" + lastLogon + "\"") + "}";
    const string UacOk = "{\"enableLua\":1,\"consentAdmin\":5,\"secureDesktop\":1}";

    [Theory]
    [InlineData("acc.uac.noSecureDesktop", "accounts", "{\"enableLua\":1,\"consentAdmin\":5,\"secureDesktop\":0}", "[]")]
    [InlineData("sys.autorun.open", "system", "\"autorunRestricted\":false", null)]
    [InlineData("sys.tpm.missing", "system", "\"tpm\":{\"present\":false,\"ready\":false}", null)]
    [InlineData("sys.lsa.off", "system", "\"lsaPpl\":false", null)]
    [InlineData("net.smbSigning.off", "network", "\"smbSigningRequired\":false", null)]
    [InlineData("net.remoteServices.running", "network", "\"winrm\":\"Running / Auto\"", null)]
    [InlineData("net.remoteServices.running", "network", "\"remoteRegistry\":\"Running / Manual\"", null)]
    [InlineData("acc.stale", "accounts", UacOk, "[{\"name\":\"olga\",\"enabled\":true,\"isAdmin\":false,\"passwordRequired\":true,\"lastLogon\":\"2026-09-01T10:00:00\"}]")]
    public void Info_Rules_Fire(string id, string section, string facts, string users)
    {
        var json = section == "accounts" ? Accounts(facts, users) : section == "system" ? System(facts) : Network(facts);
        var x = Assert.Single(Eval(TestScan.Of(json)), y => y.Id == id);
        Assert.Equal(Severity.Info, x.Severity);
    }

    [Fact]
    public void Info_Rules_Silent_WhenFine()
    {
        var f = Eval(TestScan.Of(
            Accounts(UacOk, "[" + User("olga", true, "2026-12-01T09:00:00") + "]"),
            System("\"autorunRestricted\":true,\"tpm\":{\"present\":true,\"ready\":true},\"lsaPpl\":true"),
            Network("\"smbSigningRequired\":true,\"winrm\":\"Stopped / Manual\",\"remoteRegistry\":\"Stopped / Disabled\"")));
        foreach (var id in InfoIds) Assert.DoesNotContain(f, x => x.Id == id);
    }

    [Fact]
    public void RemoteServices_NamesBothServices()
    {
        var f = Eval(TestScan.Of(Network("\"winrm\":\"Running / Auto\",\"remoteRegistry\":\"Running / Manual\"")));
        var x = Assert.Single(f, y => y.Id == "net.remoteServices.running");
        Assert.Contains("WinRM", x.Client.Title);
        Assert.Contains("Registry", RulesEngine.Evaluate(TestScan.Of(Network("\"winrm\":\"Running / Auto\",\"remoteRegistry\":\"Running / Manual\"")), Now, "en")
            .Single(y => y.Id == "net.remoteServices.running").Client.Title);
    }

    [Fact]
    public void UacOff_NoSecureDesktopFinding()
    {
        var f = Eval(TestScan.Of(Accounts("{\"enableLua\":0,\"consentAdmin\":5,\"secureDesktop\":0}")));
        Assert.Contains(f, x => x.Id == "acc.uac.off");
        Assert.DoesNotContain(f, x => x.Id == "acc.uac.noSecureDesktop");
    }

    [Theory]
    [InlineData("2026-09-19T10:00:00", true, false)]   // 90 days before 2026-12-18
    [InlineData("2026-09-18T23:59:00", true, true)]    // 91 days
    [InlineData("2026-01-01T10:00:00", false, false)]  // disabled account
    [InlineData(null, true, false)]                    // never logged on
    public void StaleAccounts_Boundary(string lastLogon, bool enabled, bool expected)
    {
        var f = Eval(TestScan.Of(Accounts(UacOk, "[" + User("olga", enabled, lastLogon) + "]")));
        var x = f.FirstOrDefault(y => y.Id == "acc.stale");
        Assert.Equal(expected, x != null);
        if (x != null) Assert.Contains("olga", x.Client.Title);
    }

    [Fact]
    public void Info_MissingFacts_NoFindings()
    {
        var f = Eval(TestScan.Of(Accounts("{}"), System("\"secureBoot\":true"), Network("\"listeners\":[]")));
        foreach (var id in InfoIds) Assert.DoesNotContain(f, x => x.Id == id);
    }
}
