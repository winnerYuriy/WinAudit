using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class RulesPoliciesTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 4);
    static List<Finding> Eval(ScanResult s) => RulesEngine.Evaluate(s, Now);
    static ScanResult Owner() => TestScan.Load("owner-pc.json");

    const string Lm = "HKEY_LOCAL_MACHINE\\\\SOFTWARE\\\\";
    const string Cu = "HKEY_CURRENT_USER\\\\SOFTWARE\\\\";

    static string E(string key, string name, string value) =>
        "{\"key\":\"" + key + "\",\"name\":\"" + name + "\",\"value\":\"" + value + "\"}";

    static ScanResult With(params string[] entries) =>
        Owner().With("policies", "entries", "[" + string.Join(",", entries) + "]");

    static List<Finding> Pol(params string[] entries) =>
        Eval(With(entries)).Where(f => f.Section == "policies").ToList();

    static string Meaning(object evidenceRow) => Facts.Str(evidenceRow, "що означає");

    [Fact]
    public void OwnerPc_NoPolicyFindings() =>
        Assert.Empty(Eval(Owner()).Where(f => f.Section == "policies"));

    [Fact]
    public void DefenderDisabledByPolicy_WarningWithMeaning()
    {
        var f = Assert.Single(Pol(E(Lm + "Policies\\\\Microsoft\\\\Windows Defender", "DisableAntiSpyware", "1"),
                                  E(Lm + "Policies\\\\Microsoft\\\\Windows Defender\\\\Real-Time Protection", "DisableRealtimeMonitoring", "1")));
        Assert.Equal("pol.defender.off", f.Id);
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Equal(2, f.Tech.Evidence.Count);
        Assert.Contains("Microsoft Defender", Meaning(f.Tech.Evidence[0]));
    }

    [Fact]
    public void DefenderPolicyAtDefaultValue_NoFinding() =>
        Assert.Empty(Pol(E(Lm + "Policies\\\\Microsoft\\\\Windows Defender", "DisableAntiSpyware", "0")));

    [Fact]
    public void KeyCaseIgnored_AndHkcuCounts()
    {
        var f = Pol(E(Cu + "policies\\\\microsoft\\\\windows\\\\system", "disablecmd", "2"));
        Assert.Contains(f, x => x.Id == "pol.tools.blocked");
    }

    [Theory]
    [InlineData("Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\System", "DisableTaskMgr", "1")]
    [InlineData("Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\System", "DisableRegistryTools", "2")]
    [InlineData("Policies\\\\Microsoft\\\\Windows\\\\System", "DisableCMD", "1")]
    [InlineData("Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\Explorer", "NoFolderOptions", "1")]
    public void SystemToolsBlocked_Critical(string path, string name, string value)
    {
        var f = Assert.Single(Pol(E(Cu + path, name, value)));
        Assert.Equal("pol.tools.blocked", f.Id);
        Assert.Equal(Severity.Critical, f.Severity);
    }

    [Fact]
    public void AlwaysInstallElevated_Critical()
    {
        var f = Assert.Single(Pol(E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\Installer", "AlwaysInstallElevated", "1")));
        Assert.Equal("pol.installer.elevated", f.Id);
        Assert.Equal(Severity.Critical, f.Severity);
    }

    [Fact]
    public void WsusServer_WarningNamesServer()
    {
        var f = Assert.Single(Pol(E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\WindowsUpdate", "WUServer", "http://127.0.0.1:8530")));
        Assert.Equal("pol.updates.wsus", f.Id);
        Assert.Equal(Severity.Warning, f.Severity);
        Assert.Contains("127.0.0.1", f.Tech.Detail);
    }

    [Fact]
    public void UpdatesDisabled_Warning() =>
        Assert.Contains(Pol(E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\WindowsUpdate\\\\AU", "NoAutoUpdate", "1")),
            x => x.Id == "pol.updates.off" && x.Severity == Severity.Warning);

    [Fact]
    public void Tweaks_OneInfoFindingListingEach()
    {
        var f = Assert.Single(Pol(
            E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\WindowsAI", "AllowRecallEnablement", "0"),
            E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\Windows Search", "AllowCortana", "0"),
            E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\GameDVR", "AllowGameDVR", "0")));
        Assert.Equal("pol.tweaks", f.Id);
        Assert.Equal(Severity.Info, f.Severity);
        Assert.Equal(3, f.Tech.Evidence.Count);
        Assert.Contains("3", f.Client.Title);
        Assert.Contains(f.Tech.Evidence, r => Meaning(r).Contains("Cortana"));
    }

    [Fact]
    public void UnknownAndCoveredPolicies_NoFindings() =>
        Assert.Empty(Pol(
            E(Lm + "Policies\\\\Microsoft\\\\TPM", "OSManagedAuthLevel", "5"),
            E(Lm + "Microsoft\\\\Windows\\\\CurrentVersion\\\\Policies\\\\System", "EnableLUA", "0"),
            E(Lm + "Policies\\\\Microsoft\\\\Windows\\\\WindowsUpdate\\\\AU", "AUOptions", "2")));

    static Dictionary<string, object> D(string key, string name, string value) =>
        new Dictionary<string, object> { { "key", key }, { "name", name }, { "value", value } };

    [Fact]
    public void Classify_KindsForEachEntry()
    {
        var items = PolicyCatalog.Classify(new List<object>
        {
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware", "1"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware", "0"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", "0"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", "0"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\TPM", "OSManagedAuthLevel", "5"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableCursorSuppression", "1"),
            D(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\MSDeploy\3", "", ""),
        });
        Assert.Equal(new[] { PolicyKind.Problem, PolicyKind.Default, PolicyKind.Tweak, PolicyKind.Covered, PolicyKind.Unknown, PolicyKind.Standard, PolicyKind.Empty },
            items.Select(i => i.Kind).ToArray());
        Assert.Equal("pol.defender.off", items[0].Group);
        Assert.Contains("Облікові записи", items[3].Meaning);
    }
}
