using System;
using System.Collections.Generic;
using System.Linq;
using WinAudit.Core;
using Xunit;

public class RulesLicenseProtectionTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 4);
    static List<Finding> Eval(ScanResult s) => RuleScenarios.Eval(s, Now);

    const string WinRetail = "{\"name\":\"Windows(R), Professional edition\",\"channel\":\"RETAIL\",\"keyChannel\":\"Retail\",\"status\":\"Licensed\",\"graceDays\":0,\"kmsHost\":\"\",\"kmsClient\":false}";
    static string License(string products, bool domain = false, string extra = "") =>
        "{\"section\":\"license\",\"data\":{\"partOfDomain\":" + (domain ? "true" : "false") + ",\"products\":[" + products + "],\"kmsRegistry\":[],\"ifeoHooks\":[],\"activatorFiles\":[],\"activatorTasks\":[],\"activatorServices\":[],\"defenderExclusions\":[],\"hostsBlocked\":[],\"repacks\":[]" + extra + "}}";
    static string Kms(string name, int grace = 178, string host = "") =>
        "{\"name\":\"" + name + "\",\"channel\":\"VOLUME_KMSCLIENT\",\"keyChannel\":\"Volume:GVLK\",\"status\":\"Licensed\",\"graceDays\":" + grace + ",\"kmsHost\":\"" + host + "\",\"kmsClient\":true}";
    static string Protection(string av, string defender = "null", string exclusions = "{\"paths\":[],\"processes\":[],\"extensions\":[]}", string threats = "[]", string extra = "") =>
        "{\"section\":\"protection\",\"data\":{\"avProducts\":" + av + ",\"defender\":" + defender + ",\"exclusions\":" + exclusions + ",\"threats\":" + threats + ",\"smartScreen\":null" + extra + "}}";

    [Fact]
    public void PirateProneOldVersion_IsTechOnlyInfoInLicenseSection()
    {
        var f = Eval(TestScan.Load("owner-pc.json").With("license", "pirateProne",
            "[{\"name\":\"Adobe Photoshop CS5\",\"publisher\":\"Adobe Systems Incorporated\",\"version\":\"12.0\"}]"));
        var x = Assert.Single(f, y => y.Id == "lic.oldPirateProne");
        Assert.Equal(Severity.Info, x.Severity);
        Assert.Equal("license", x.Section);
        Assert.Single(x.Tech.Evidence);
        Assert.Contains("Adobe Photoshop CS5", x.Tech.Detail);
    }

    [Fact]
    public void NoPirateProneFacts_NoFinding() =>   // data from v0.1.x has no "pirateProne" key
        Assert.DoesNotContain(Eval(TestScan.Load("owner-pc.json")), y => y.Id == "lic.oldPirateProne");

    [Fact]
    public void OwnerPc_HasExpectedCriticals()
    {
        var f = Eval(TestScan.Load("owner-pc.json"));
        Assert.Contains(f, x => x.Id == "lic.kms.home" && x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Id == "lic.repack" && x.Severity == Severity.Warning);
        Assert.Contains(f, x => x.Id == "lic.hosts.other" && x.Severity == Severity.Warning);
        Assert.Contains(f, x => x.Id == "lic.ok");
        Assert.DoesNotContain(f, x => x.Id == "prot.av.none");
        Assert.Contains(f, x => x.Id == "prot.ok" && x.Client.Title.Contains("ESET"));
    }

    [Fact]
    public void Evaluate_StoresFindingsInSectionsAndSortsBySeverity()
    {
        var scan = TestScan.Load("owner-pc.json");
        var f = Eval(scan);
        Assert.Contains(scan.Get("license").Findings, x => x.Id == "lic.kms.home");
        Assert.True(f.Select(x => (int)x.Severity).SequenceEqual(f.Select(x => (int)x.Severity).OrderByDescending(x => x)));
        Assert.All(f, x => Assert.False(string.IsNullOrEmpty(x.Section)));
    }

    [Fact]
    public void Evaluate_Twice_DoesNotDuplicateSectionFindings()
    {
        var scan = TestScan.Load("owner-pc.json");
        Eval(scan);
        var n = scan.Get("license").Findings.Count;
        Eval(scan);
        Assert.Equal(n, scan.Get("license").Findings.Count);
    }

    [Fact]
    public void Protection_ThirdPartyAvEnabled_DefenderNull_NoCritical()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":false,\"upToDate\":true},{\"name\":\"ESET Security\",\"enabled\":true,\"upToDate\":true}]")));
        Assert.DoesNotContain(f, x => x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Id == "prot.ok");
    }

    [Fact]
    public void Protection_NoEnabledAv_Critical()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":false,\"upToDate\":true}]")));
        Assert.Contains(f, x => x.Id == "prot.av.none" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "prot.ok");
    }

    // Defender switched off because ESET took over, but Security Center's product list came back without ESET:
    // Windows still reports antivirus health as good, so this is not an unprotected PC.
    const string DefenderOff = "[{\"name\":\"Windows Defender\",\"enabled\":false,\"upToDate\":true}]";

    [Fact]
    public void Protection_DefenderOff_ThirdPartyNotListed_WscGood_NoCritical()
    {
        var f = Eval(TestScan.Of(Protection(DefenderOff, extra: ",\"wscAvHealth\":\"good\",\"amRunningMode\":\"Not running\",\"scError\":null")));
        Assert.DoesNotContain(f, x => x.Severity == Severity.Critical);
        var x1 = Assert.Single(f, x => x.Id == "prot.av.unlisted");
        Assert.Equal(Severity.Info, x1.Severity);
        Assert.Contains("good", x1.Tech.Detail);
    }

    [Fact]
    public void Protection_DefenderPassive_ThirdPartyNotListed_NoCritical()
    {
        var f = Eval(TestScan.Of(Protection(DefenderOff,
            "{\"mode\":\"Passive Mode\",\"realTime\":false,\"signatureAgeDays\":0,\"tamperProtected\":false}")));
        Assert.DoesNotContain(f, x => x.Id == "prot.av.none");
        Assert.Contains(f, x => x.Id == "prot.av.unlisted");
        Assert.DoesNotContain(f, x => x.Id == "prot.realtime.off");
    }

    [Fact]
    public void Protection_SecurityCenterFailed_DefenderFallbackOff_WscGood_NoCritical()
    {
        var f = Eval(TestScan.Of(Protection(DefenderOff, extra: ",\"wscAvHealth\":\"good\",\"scError\":\"Invalid class\"")));
        Assert.DoesNotContain(f, x => x.Id == "prot.av.none");
        Assert.Contains("Invalid class", Assert.Single(f, x => x.Id == "prot.av.unlisted").Tech.Detail);
    }

    [Fact]
    public void Protection_NoEnabledAv_WscPoor_StillCritical()
    {
        var f = Eval(TestScan.Of(Protection(DefenderOff, extra: ",\"wscAvHealth\":\"poor\",\"amRunningMode\":\"Normal\"")));
        Assert.Contains(f, x => x.Id == "prot.av.none" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "prot.av.unlisted");
    }

    // The case from a real PC: Security Center lists only Windows Defender (productState 393472, off) although
    // ESET Internet Security is installed and running; Windows health is not "good".
    const string EsetService = ",\"avServices\":[{\"vendor\":\"ESET\",\"service\":\"ekrn\",\"displayName\":\"ESET Service\",\"signer\":\"ESET, spol. s r.o.\"}]";

    [Fact]
    public void Protection_DefenderOff_EsetRunningButNotRegistered_WarningNotCritical()
    {
        var f = Eval(TestScan.Of(Protection(DefenderOff, extra: ",\"wscAvHealth\":\"poor\",\"amRunningMode\":null" + EsetService)));
        Assert.DoesNotContain(f, x => x.Id == "prot.av.none");
        var w = Assert.Single(f, x => x.Id == "prot.av.notRegistered");
        Assert.Equal(Severity.Warning, w.Severity);
        Assert.Contains("ESET", w.Client.Title);
        Assert.Contains("ekrn", w.Tech.Detail);
    }

    [Fact]
    public void Protection_EsetRunningAndListed_IsOkWithoutNotRegistered()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":false,\"upToDate\":true},{\"name\":\"ESET Internet Security\",\"enabled\":true,\"upToDate\":true}]",
            extra: EsetService)));
        Assert.Contains(f, x => x.Id == "prot.ok");
        Assert.DoesNotContain(f, x => x.Id == "prot.av.notRegistered");
    }

    [Fact]
    public void Protection_ThirdPartyListed_WscGood_IsOk()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":false,\"upToDate\":true},{\"name\":\"ESET Internet Security\",\"enabled\":true,\"upToDate\":true}]",
            extra: ",\"wscAvHealth\":\"good\"")));
        Assert.Contains(f, x => x.Id == "prot.ok" && x.Client.Title.Contains("ESET"));
        Assert.DoesNotContain(f, x => x.Id == "prot.av.unlisted");
    }

    [Fact]
    public void Protection_EnabledButNotUpToDate_Outdated()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Kaspersky\",\"enabled\":true,\"upToDate\":false}]")));
        Assert.Contains(f, x => x.Id == "prot.av.outdated" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "prot.ok");
    }

    [Fact]
    public void Protection_DefenderOnlyWithOldSignatures_Outdated()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]",
            "{\"mode\":\"Normal\",\"realTime\":true,\"signatureAgeDays\":8,\"tamperProtected\":true}")));
        Assert.Contains(f, x => x.Id == "prot.av.outdated");
    }

    [Fact]
    public void Protection_DefenderFreshSignatures_Ok()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]",
            "{\"mode\":\"Normal\",\"realTime\":true,\"signatureAgeDays\":1,\"tamperProtected\":true}")));
        Assert.DoesNotContain(f, x => x.Id == "prot.av.outdated");
        Assert.Contains(f, x => x.Id == "prot.ok" && x.Client.Title.Contains("Windows Defender"));
    }

    [Fact]
    public void Protection_ActiveThreat_Critical()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]", "null",
            threats: "[{\"name\":\"Trojan:Win32/X\",\"active\":true},{\"name\":\"Old\",\"active\":false}]")));
        var t = Assert.Single(f, x => x.Id == "prot.threats.active");
        Assert.Equal(Severity.Critical, t.Severity);
    }

    [Fact]
    public void Protection_Exclusions_Warning()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]", "null",
            "{\"paths\":[\"C:\\\\Tools\"],\"processes\":[],\"extensions\":[]}")));
        Assert.Contains(f, x => x.Id == "prot.exclusions" && x.Severity == Severity.Warning);
    }

    [Fact]
    public void Protection_ExclusionsNA_Ignored()
    {
        var f = Eval(TestScan.Of(Protection("[{\"name\":\"Windows Defender\",\"enabled\":true,\"upToDate\":true}]", "null",
            "{\"paths\":[\"N/A: Must be an administrator to view exclusions\"],\"processes\":[],\"extensions\":[]}")));
        Assert.DoesNotContain(f, x => x.Id == "prot.exclusions");
    }

    [Fact]
    public void License_KmsHome_OneFindingPerProduct()
    {
        var f = Eval(TestScan.Of(License(WinRetail + "," + Kms("Office 16") + "," + Kms("Office 15"))));
        Assert.Equal(2, f.Count(x => x.Id == "lic.kms.home"));
    }

    [Fact]
    public void License_Kms38_Critical()
    {
        var f = Eval(TestScan.Of(License(Kms("Windows(R), Professional edition", 4400))));
        Assert.Contains(f, x => x.Id == "lic.kms38" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "lic.ok");
    }

    [Fact]
    public void License_KmsLocalHost_Critical()
    {
        var f = Eval(TestScan.Of(License(Kms("Office 16", 180, "127.0.0.2"))));
        Assert.Contains(f, x => x.Id == "lic.kms.local");
    }

    [Fact]
    public void License_KmsOnDomain_InfoOnly()
    {
        var f = Eval(TestScan.Of(License(Kms("Windows(R), Enterprise edition"), domain: true)));
        Assert.Contains(f, x => x.Id == "lic.kms.domain" && x.Severity == Severity.Info);
        Assert.DoesNotContain(f, x => x.Severity == Severity.Critical);
    }

    [Fact]
    public void License_ActivatorTraces_OneCritical()
    {
        var f = Eval(TestScan.Of(License(WinRetail).Replace("\"activatorFiles\":[]", "\"activatorFiles\":[\"C:\\\\Windows\\\\AAct.exe\"]")
            .Replace("\"ifeoHooks\":[]", "\"ifeoHooks\":[{\"exe\":\"SppExtComObj.exe\",\"debugger\":\"x\",\"verifierDlls\":\"\"}]")));
        var a = Assert.Single(f, x => x.Id == "lic.activator");
        Assert.Equal(Severity.Critical, a.Severity);
        Assert.Equal(2, a.Tech.Evidence.Count);
    }

    [Fact]
    public void License_IfeoOnOtherExe_NotActivator()
    {
        var f = Eval(TestScan.Of(License(WinRetail).Replace("\"ifeoHooks\":[]", "\"ifeoHooks\":[{\"exe\":\"notepad.exe\",\"debugger\":\"x\",\"verifierDlls\":\"\"}]")));
        Assert.DoesNotContain(f, x => x.Id == "lic.activator");
    }

    [Fact]
    public void License_HostsBlocksMicrosoft_Critical()
    {
        var f = Eval(TestScan.Of(License(WinRetail).Replace("\"hostsBlocked\":[]", "\"hostsBlocked\":[\"activation.sls.microsoft.com\"]")));
        Assert.Contains(f, x => x.Id == "lic.hosts.ms" && x.Severity == Severity.Critical);
        Assert.DoesNotContain(f, x => x.Id == "lic.hosts.other");
    }

    [Fact]
    public void License_NotActivated_Warning()
    {
        var f = Eval(TestScan.Of(License(WinRetail.Replace("\"status\":\"Licensed\"", "\"status\":\"Notification\""))));
        Assert.Contains(f, x => x.Id == "lic.notActivated" && x.Severity == Severity.Warning);
        Assert.DoesNotContain(f, x => x.Id == "lic.ok");
    }

    [Fact]
    public void Rules_SkipFailedSection()
    {
        var scan = TestScan.Of();
        scan.Sections.Add(SectionResult.Failed("license", "Ліцензія та активатори", "x", 1));
        Assert.DoesNotContain(Eval(scan), x => x.Id.StartsWith("lic."));
    }

    [Theory]
    [InlineData("critical,warning", "critical")]
    [InlineData("warning,ok", "risk")]
    [InlineData("ok,info", "good")]
    [InlineData("", "good")]
    public void OverallRating_FollowsSpec(string sevs, string expected)
    {
        var list = sevs.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => new Finding { Severity = (Severity)Enum.Parse(typeof(Severity), s, true) });
        Assert.Equal(expected, RulesEngine.OverallRating(list));
    }

    [Fact]
    public void Client_Texts_HaveNoTechnicalTokens()
    {
        foreach (var x in Eval(TestScan.Load("owner-pc.json")))
            foreach (var t in new[] { x.Client.Title, x.Client.Risk, x.Client.Action })
            {
                if (t == null) continue;
                foreach (var bad in new[] { "\\", ".exe", "0.0.0.0", "HKLM", "KMS_Client", "GVLK" })
                    Assert.False(t.Contains(bad), x.Id + ": '" + t + "' contains " + bad);
            }
    }

    [Fact]
    public void NonOkFindings_HaveRiskAndAction()
    {
        foreach (var x in Eval(TestScan.Load("owner-pc.json")).Where(x => x.Severity >= Severity.Warning))
        {
            Assert.False(string.IsNullOrWhiteSpace(x.Client.Title), x.Id);
            Assert.False(string.IsNullOrWhiteSpace(x.Client.Risk), x.Id);
            Assert.False(string.IsNullOrWhiteSpace(x.Client.Action), x.Id);
            Assert.False(string.IsNullOrWhiteSpace(x.Tech.Detail), x.Id);
        }
    }
}
