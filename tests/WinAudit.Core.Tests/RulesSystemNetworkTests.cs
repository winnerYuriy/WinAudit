using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class RulesSystemNetworkTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 4);
    static List<Finding> Eval(ScanResult s) => RulesEngine.Evaluate(s, Now);
    static ScanResult Owner() => TestScan.Load("owner-pc.json");

    // ---------- updates ----------
    [Fact]
    public void Updates_LastSecurityUpdate61DaysAgo_Warning()
    {
        var f = Eval(Owner().With("updates", "lastSecurityUpdate", "2026-10-04"));
        Assert.Contains(f, x => x.Id == "upd.stale" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(f, x => x.Id == "upd.ok");
    }

    [Fact]
    public void Updates_LastSecurityUpdate59DaysAgo_NoStale() =>
        Assert.DoesNotContain(Eval(Owner().With("updates", "lastSecurityUpdate", "2026-10-06")), x => x.Id == "upd.stale");

    [Fact]
    public void Updates_NoSecurityUpdateKnown_Stale() =>
        Assert.Contains(Eval(Owner().With("updates", "lastSecurityUpdate", null)), x => x.Id == "upd.stale");

    [Fact]
    public void Updates_PendingOnlyDrivers_NoPendingWarning() =>
        Assert.DoesNotContain(Eval(Owner().With("updates", "pending", "[\"AOC International (Europe) GmbH - Monitor - 7/16/2016 12:00:00 AM - 1.0.0.0\"]")), x => x.Id == "upd.pending");

    [Fact]
    public void Updates_PendingNull_NotSearched_NoPendingWarning() =>
        Assert.DoesNotContain(Eval(Owner().With("updates", "pending", null)), x => x.Id == "upd.pending");

    [Fact]
    public void Updates_PendingCumulative_Warning() =>
        Assert.Contains(Eval(Owner().With("updates", "pending", "[\"2026-12 Cumulative Update for Windows 11 (KB5140000)\"]")), x => x.Id == "upd.pending");

    [Fact]
    public void Updates_AuOptions2_NotifyOnly()
    {
        var f = Eval(Owner());
        Assert.Contains(f, x => x.Id == "upd.notifyOnly" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(f, x => x.Id == "upd.ok");
    }

    [Fact]
    public void Updates_AuOptions1_Disabled_Critical() =>
        Assert.Contains(Eval(Owner().With("updates", "auOptions", 1L)), x => x.Id == "upd.disabled" && x.Severity == Severity.Critical);

    [Fact]
    public void Updates_ServiceDisabled_Critical() =>
        Assert.Contains(Eval(Owner().With("updates", "wuService.startType", "Disabled")), x => x.Id == "upd.disabled");

    [Fact]
    public void Updates_Healthy_Ok() =>
        Assert.Contains(Eval(Owner().With("updates", "auOptions", null)), x => x.Id == "upd.ok");

    [Fact]
    public void Updates_Windows10_Warning()
    {
        Assert.Contains(Eval(Owner().With("updates", "isWindows10", true)), x => x.Id == "upd.win10" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(Eval(Owner()), x => x.Id == "upd.win10");
    }

    // ---------- firewall ----------
    [Fact]
    public void Firewall_ProfileOffButEsetFirewallOn_NoWarning()
    {
        var f = Eval(Owner().With("firewall", "profiles", "[{\"name\":\"Public\",\"enabled\":false,\"defaultInbound\":\"Block\"}]"));
        Assert.DoesNotContain(f, x => x.Id == "fw.off");
        Assert.Contains(f, x => x.Id == "fw.ok");
    }

    [Fact]
    public void Firewall_ProfileOffNoThirdParty_Warning()
    {
        var f = Eval(Owner().With("firewall", "profiles", "[{\"name\":\"Public\",\"enabled\":false,\"defaultInbound\":\"Block\"}]")
                            .With("firewall", "thirdPartyFirewalls", "[]"));
        Assert.Contains(f, x => x.Id == "fw.off" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(f, x => x.Id == "fw.ok");
    }

    // ---------- network ----------
    [Fact]
    public void Network_OwnerPc_RedisFirebirdPostgresExposed()
    {
        var f = Eval(Owner()).Where(x => x.Id == "net.db.exposed").ToList();
        Assert.Equal(3, f.Count);
        Assert.Contains(f, x => x.Client.Title.Contains("Redis") && x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Client.Title.Contains("PostgreSQL") && x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Client.Title.Contains("Firebird") && x.Severity == Severity.Warning);
    }

    [Fact]
    public void Network_DbOnLoopback_NoFinding()
    {
        var f = Eval(Owner().With("network", "listeners",
            "[{\"proto\":\"TCP\",\"address\":\"127.0.0.1\",\"port\":6379,\"process\":\"redis-server\",\"path\":\"C:\\\\r\\\\redis-server.exe\"}]"));
        Assert.DoesNotContain(f, x => x.Id == "net.db.exposed");
    }

    [Fact]
    public void Network_DbExposed_NoFirewallSection_Critical()
    {
        var scan = Owner();
        scan.Sections.Remove(scan.Get("firewall"));
        var f = Eval(scan).Where(x => x.Id == "net.db.exposed").ToList();
        Assert.All(f, x => Assert.Equal(Severity.Critical, x.Severity));
        Assert.Equal(3, f.Count);
    }

    [Fact]
    public void Network_DbExposed_AllowAnyRule_Critical()
    {
        var f = Eval(Owner().With("firewall", "inboundAllowRules", "[{\"name\":\"Allow all\",\"profile\":\"Any\",\"protocol\":\"Any\",\"port\":\"Any\",\"program\":\"Any\"}]"));
        Assert.Contains(f, x => x.Id == "net.db.exposed" && x.Client.Title.Contains("Firebird") && x.Severity == Severity.Critical);
    }

    static Finding Postgres(string rulesJson) =>
        Eval(Owner().With("firewall", "inboundAllowRules", rulesJson)).Single(x => x.Id == "net.db.exposed" && x.Client.Title.Contains("PostgreSQL"));

    static string PgRule(string remote) =>
        "{\"name\":\"SALARIS PostgreSQL 5432\",\"profile\":\"Domain, Private\",\"protocol\":\"TCP\",\"port\":\"5432\",\"program\":\"\",\"remote\":\"" + remote + "\"}";

    [Fact]
    public void Network_DbExposed_RuleLimitedToLocalSubnet_Warning()
    {
        var f = Postgres("[" + PgRule("LocalSubnet") + "]");
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Contains("local network", f.Tech.Detail);
        Assert.Contains("лише комп'ютери локальної мережі", f.Client.Risk);
    }

    [Fact]
    public void Network_DbExposed_RuleLimitedToPrivateAddresses_Warning()
    {
        Assert.Equal(Severity.Warning, Postgres("[" + PgRule("192.168.1.0/255.255.255.0,10.0.0.5,172.16.0.0/12") + "]").Severity);
        Assert.Equal(Severity.Warning, Postgres("[" + PgRule("192.168.1.10-192.168.1.20") + "]").Severity);
    }

    [Fact]
    public void Network_DbExposed_OneRuleOpenToAnyone_Critical()
    {
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("LocalSubnet") + "," + PgRule("Any") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("203.0.113.5") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("172.32.0.1") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("LocalSubnet,Internet") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("192.168.0.0/8") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("10.0.0.0/255.0.0.0,192.168.0.0/255.0.0.0") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("192.168.1.10-203.0.113.5") + "]").Severity);
        Assert.Equal(Severity.Critical, Postgres("[" + PgRule("10.0.0.1-192.168.0.1") + "]").Severity);
    }

    [Fact]
    public void Network_DbExposed_RuleWithoutRemoteData_Critical() =>
        Assert.Equal(Severity.Critical, Postgres("[{\"name\":\"pg\",\"profile\":\"Any\",\"protocol\":\"TCP\",\"port\":\"5432\",\"program\":\"\"}]").Severity);

    [Fact]
    public void Network_RdpWithNla_Warning_WithoutNla_Critical()
    {
        Assert.Contains(Eval(Owner()), x => x.Id == "net.rdp.enabled" && x.Severity == Severity.Warning);
        var f = Eval(Owner().With("network", "rdp.nla", false));
        Assert.Contains(f, x => x.Id == "net.rdp.noNla" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "net.rdp.enabled");
        Assert.DoesNotContain(Eval(Owner().With("network", "rdp.enabled", false)), x => x.Id.StartsWith("net.rdp"));
    }

    [Fact]
    public void Network_Smb1_CriticalElseOk()
    {
        Assert.Contains(Eval(Owner()), x => x.Id == "net.smb1.ok");
        Assert.Contains(Eval(Owner().With("network", "smb1.feature", "Enabled")), x => x.Id == "net.smb1" && x.Severity == Severity.Critical);
        Assert.Contains(Eval(Owner().With("network", "smb1.server", true)), x => x.Id == "net.smb1");
    }

    [Fact]
    public void Network_AnyDeskServiceAutostart_Warning()
    {
        var f = Assert.Single(Eval(Owner()), x => x.Id == "net.remoteTool");
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Contains("AnyDesk", f.Client.Title);
    }

    [Fact]
    public void Network_ShareEveryone_WarningExceptAdminShares()
    {
        Assert.DoesNotContain(Eval(Owner()), x => x.Id == "net.share.everyone");
        var f = Eval(Owner().With("network", "shares", "[{\"name\":\"Docs\",\"path\":\"D:\\\\Docs\",\"everyone\":true},{\"name\":\"X$\",\"path\":\"D:\\\\\",\"everyone\":true}]"));
        var s = Assert.Single(f, x => x.Id == "net.share.everyone");
        Assert.Single(s.Tech.Evidence);
    }

    [Fact]
    public void Network_InfoFindings()
    {
        var f = Eval(Owner());
        Assert.Contains(f, x => x.Id == "net.llmnr" && x.Severity == Severity.Info);
        Assert.Contains(f, x => x.Id == "net.netbios" && x.Severity == Severity.Info);
        Assert.DoesNotContain(f, x => x.Id == "net.proxy");
        Assert.Contains(Eval(Owner().With("network", "proxy.pac", "http://wpad/x.pac")), x => x.Id == "net.proxy" && x.Severity == Severity.Info);
    }

    // ---------- accounts ----------
    [Fact]
    public void Accounts_UacOff_Critical() =>
        Assert.Contains(Eval(Owner().With("accounts", "uac.enableLua", 0L)), x => x.Id == "acc.uac.off" && x.Severity == Severity.Critical);

    [Fact]
    public void Accounts_UacSilent_Warning() =>
        Assert.Contains(Eval(Owner().With("accounts", "uac.consentAdmin", 0L)), x => x.Id == "acc.uac.silent" && x.Severity == Severity.Warning);

    [Fact]
    public void Accounts_OwnerPc()
    {
        var f = Eval(Owner());
        Assert.DoesNotContain(f, x => x.Id.StartsWith("acc.uac"));
        // PasswordRequired=False is common on healthy OOBE/Microsoft-account admins → tech-only Info
        var a = Assert.Single(f, x => x.Id == "acc.admin.noPassword");
        Assert.Equal(Severity.Info, a.Severity);
        Assert.Single(a.Tech.Evidence);
        Assert.Contains(f, x => x.Id == "acc.minPwd0" && x.Severity == Severity.Info);
    }

    [Fact]
    public void Accounts_PlaintextPasswordAndAutologon()
    {
        var f = Eval(Owner().With("accounts", "plaintextPassword", true).With("accounts", "autoAdminLogon", true));
        Assert.Contains(f, x => x.Id == "acc.plaintextPassword" && x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Id == "acc.autologon" && x.Severity == Severity.Warning);
    }

    // ---------- system ----------
    [Fact]
    public void System_BitLockerOffOnSystemDriveOnly_Warning()
    {
        Assert.Contains(Eval(Owner()), x => x.Id == "sys.bitlocker.off");
        var f = Eval(Owner().With("system", "bitlocker", "[{\"mount\":\"C:\",\"protection\":\"On\",\"status\":\"FullyEncrypted\"},{\"mount\":\"D:\",\"protection\":\"Off\",\"status\":\"FullyDecrypted\"}]"));
        Assert.DoesNotContain(f, x => x.Id == "sys.bitlocker.off");
    }

    [Fact]
    public void System_OwnerPc()
    {
        var f = Eval(Owner());
        Assert.Contains(f, x => x.Id == "sys.secureBoot.off" && x.Severity == Severity.Warning);
        Assert.Contains(f, x => x.Id == "sys.hvci.ok" && x.Severity == Severity.Ok);
        Assert.Contains(f, x => x.Id == "sys.wsh" && x.Severity == Severity.Info);
        Assert.DoesNotContain(Eval(Owner().With("system", "secureBoot", null)), x => x.Id == "sys.secureBoot.off");
    }
}
