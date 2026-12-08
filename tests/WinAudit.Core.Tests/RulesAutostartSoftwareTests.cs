using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class RulesAutostartSoftwareTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 4);
    static List<Finding> Eval(ScanResult s) => RulesEngine.Evaluate(s, Now);
    static ScanResult Owner() => TestScan.Load("owner-pc.json");

    [Fact]
    public void OwnerPc_Office2016Critical()
    {
        var f = Assert.Single(Eval(Owner()), x => x.Id == "sw.office.unsupported");
        Assert.Equal(Severity.Critical, f.Severity);
    }

    [Theory]
    [InlineData("Microsoft Office Professional Plus 2013", true)]
    [InlineData("Microsoft Office Standard 2019", true)]
    [InlineData("Microsoft Office LTSC Professional Plus 2021", true)]
    [InlineData("Microsoft Office Home and Business 2021", true)]
    [InlineData("Microsoft Office LTSC Professional Plus 2024", false)]
    [InlineData("Microsoft 365 Apps for business", false)]
    [InlineData("Microsoft Office 365 ProPlus 2016", false)]
    [InlineData("OnlyOffice Desktop Editors 2016", false)]
    public void Office_Versions(string name, bool flagged)
    {
        var f = Eval(Owner().With("software", "programs", "[{\"name\":\"" + name + "\",\"version\":\"1\",\"publisher\":\"x\",\"installDate\":null}]"));
        Assert.Equal(flagged, f.Any(x => x.Id == "sw.office.unsupported"));
    }

    [Fact]
    public void OwnerPc_WinhanceTasksWarning()
    {
        var f = Assert.Single(Eval(Owner()), x => x.Id == "auto.suspiciousTasks");
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Equal(2, f.Tech.Evidence.Count);
        Assert.DoesNotContain(Eval(Owner()), x => x.Id == "auto.disguisedTask");
    }

    [Fact]
    public void DisguisedTask_Critical()
    {
        var f = Eval(Owner().With("autostart", "suspiciousTasks",
            "[{\"task\":\"\\\\Microsoft\\\\Windows\\\\Updater\",\"runAs\":\"SYSTEM\",\"signer\":\"UNSIGNED/NotSigned\",\"flags\":[\"NON-MICROSOFT FILE IN \\\\Microsoft\\\\ FOLDER (disguise?)\",\"unsigned\"],\"action\":\"C:\\\\Users\\\\Public\\\\u.exe\"}]"));
        Assert.Contains(f, x => x.Id == "auto.disguisedTask" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "auto.suspiciousTasks");
    }

    [Fact]
    public void OrphanTaskInMicrosoftFolder_NotCritical()
    {
        var f = Eval(Owner().With("autostart", "suspiciousTasks",
            "[{\"task\":\"\\\\Microsoft\\\\Windows\\\\UpdateOrchestrator\\\\USO_UxBroker\",\"runAs\":\"SYSTEM\",\"signer\":\"FILE NOT FOUND\",\"flags\":[\"file missing (orphan task)\"],\"action\":\"%systemroot%\\\\system32\\\\MusNotification.exe\"}]"));
        Assert.DoesNotContain(f, x => x.Id == "auto.disguisedTask");
    }

    [Fact]
    public void OrphanOnlyTasks_InfoNotWarning()
    {
        var f = Eval(Owner());
        var o = Assert.Single(f, x => x.Id == "auto.orphanTasks");
        Assert.Equal(Severity.Info, o.Severity);
        Assert.Single(o.Tech.Evidence);
        var only = Eval(Owner().With("autostart", "suspiciousTasks",
            "[{\"task\":\"\\\\Microsoft\\\\Office\\\\Office 15 Subscription Heartbeat\",\"runAs\":\"SYSTEM\",\"signer\":\"FILE NOT FOUND\",\"flags\":[\"file missing (orphan task)\"],\"action\":\"x\"}]"));
        Assert.DoesNotContain(only, x => x.Id == "auto.suspiciousTasks");
    }

    static string Task(string task, string signer, string flags) =>
        "{\"task\":\"" + task + "\",\"runAs\":\"user\",\"signer\":\"" + signer + "\",\"flags\":[" + flags + "],\"action\":\"x\"}";

    [Fact]
    public void SignedTaskInUserFolder_NotSuspicious()
    {
        var f = Eval(Owner().With("autostart", "suspiciousTasks",
            "[" + Task("\\\\OneDrive Standalone Update Task-S-1-5-21-1", "Microsoft Corporation", "\"runs from user-writable folder\"") + "]"));
        Assert.DoesNotContain(f, x => x.Id == "auto.suspiciousTasks");
    }

    [Fact]
    public void UnsignedTaskInUserFolder_StillSuspicious()
    {
        var f = Eval(Owner().With("autostart", "suspiciousTasks",
            "[" + Task("\\\\Updater", "UNSIGNED/NotSigned", "\"unsigned\",\"runs from user-writable folder\"") + "]"));
        Assert.Contains(f, x => x.Id == "auto.suspiciousTasks" && x.Severity == Severity.Warning);
    }

    [Fact]
    public void UnsignedRunningProcessOnly_NotWarning()
    {
        // WinAudit.exe itself is unsigned and always running during the scan
        var f = Eval(Owner().With("autostart", "startup", "[]")
            .With("autostart", "processes", "[{\"name\":\"WinAudit\",\"count\":1,\"signer\":\"UNSIGNED/NotSigned\",\"path\":\"E:\\\\WinAudit.exe\"}]"));
        Assert.DoesNotContain(f, x => x.Id == "auto.unsigned");
    }

    [Fact]
    public void UnsignedStartup_Warning()
    {
        var f = Assert.Single(Eval(Owner()), x => x.Id == "auto.unsigned");
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Single(f.Tech.Evidence);
    }

    [Fact]
    public void UnquotedServices_Info() =>
        Assert.Contains(Eval(Owner().With("autostart", "unquotedServices", "[{\"name\":\"Svc\",\"path\":\"C:\\\\Program Files\\\\A B\\\\s.exe\"}]")),
            x => x.Id == "auto.unquoted" && x.Severity == Severity.Info);

    [Fact]
    public void ForcedExtensionsPolicy_Warning()
    {
        Assert.DoesNotContain(Eval(Owner()), x => x.Id == "br.forcedExtensions");
        var f = Eval(Owner().With("policies", "entries", "[{\"key\":\"HKLM\\\\SOFTWARE\\\\Policies\\\\Google\\\\Chrome\\\\ExtensionInstallForcelist\",\"name\":\"1\",\"value\":\"abc;https://x\"}]"));
        Assert.Contains(f, x => x.Id == "br.forcedExtensions" && x.Severity == Severity.Warning);
    }

    [Fact]
    public void RiskyExtensions_Info()
    {
        var f = Assert.Single(Eval(Owner()), x => x.Id == "br.riskyExtensions");
        Assert.Equal(Severity.Info, f.Severity);
        Assert.DoesNotContain(Eval(Owner().With("browsers", "chromium", "[{\"browser\":\"Chrome\",\"profile\":\"Default\",\"id\":\"a\",\"name\":\"Dark\",\"version\":\"1\",\"mv\":3,\"permissions\":[\"storage\"]}]")),
            x => x.Id == "br.riskyExtensions");
    }

    [Fact]
    public void Vpn_Info()
    {
        Assert.DoesNotContain(Eval(Owner()), x => x.Id == "net.vpn");
        var f = Eval(Owner().With("network", "listeners", "[{\"proto\":\"UDP\",\"address\":\"0.0.0.0\",\"port\":9993,\"process\":\"zerotier-one_x64\",\"path\":\"C:\\\\z.exe\"}]"));
        var v = Assert.Single(f, x => x.Id == "net.vpn");
        Assert.Equal(Severity.Info, v.Severity);
        Assert.Contains("ZeroTier", v.Client.Title);
    }
}
