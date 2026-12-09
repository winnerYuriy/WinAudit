using System;
using System.Collections.Generic;
using System.Linq;

namespace WinAudit.Core
{
    /// <summary>How one registry policy value is treated.</summary>
    public enum PolicyKind
    {
        /// <summary>Weakens protection or is a sign of malware: becomes a finding of its group.</summary>
        Problem,
        /// <summary>Turns off a Windows feature or telemetry ("tweaker"): one Info finding lists them all.</summary>
        Tweak,
        /// <summary>Known and assessed in another section (UAC, Windows Update mode...): no finding here.</summary>
        Covered,
        /// <summary>Known policy at a value that changes nothing important.</summary>
        Default,
        /// <summary>Under SOFTWARE\Policies but not in the catalog.</summary>
        Unknown,
        /// <summary>Not in the catalog, under ...\CurrentVersion\Policies, where Windows keeps its own defaults.</summary>
        Standard,
        /// <summary>Empty default value of a key: nothing to show.</summary>
        Empty,
    }

    /// <summary>One collected policy value with its interpretation.</summary>
    public sealed class PolicyItem
    {
        public string Key;
        public string Name;
        public string Value;
        public PolicyKind Kind;
        /// <summary>Finding id for Problem items ("pol.defender.off"), otherwise null.</summary>
        public string Group;
        /// <summary>What the value means, in the language Classify was asked for; null for Unknown/Standard/Empty.</summary>
        public string Meaning;
    }

    /// <summary>Finding produced for a group of Problem items; its texts are the catalog keys &lt;Id&gt;.title, .risk, .action.</summary>
    public sealed class PolicyGroup
    {
        public string Id;
        public Severity Severity;
    }

    /// <summary>Known policies of HKLM/HKCU\SOFTWARE\Policies and ...\CurrentVersion\Policies
    /// and what each value means for security.</summary>
    public static class PolicyCatalog
    {
        private const string Pol = @"SOFTWARE\Policies\Microsoft\";
        private const string Cvp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\";

        private sealed class Def
        {
            public string Path;      // relative to the hive, e.g. SOFTWARE\Policies\Microsoft\Windows\GameDVR
            public string Name;      // value name; null = any value of the key
            public string[] Values;  // values that trigger Kind; null = any non-empty value
            public PolicyKind Kind;
            public string Group;
            public string MeaningKey;   // catalog key of what the value means
        }

        public static readonly IReadOnlyList<PolicyGroup> Groups = new[]
        {
            new PolicyGroup { Id = "pol.tools.blocked", Severity = Severity.Critical },
            new PolicyGroup { Id = "pol.installer.elevated", Severity = Severity.Critical },
            new PolicyGroup { Id = "pol.defender.off", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.smartscreen.off", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.updates.off", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.updates.wsus", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.firewall.off", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.restore.off", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.user.restricted", Severity = Severity.Warning },
            new PolicyGroup { Id = "pol.remote.weak", Severity = Severity.Warning },
        };

        private static readonly Def[] Defs = Build();

        private static Def[] Build()
        {
            var d = new List<Def>();
            Action<string, string, string, PolicyKind, string, string> add = (path, name, values, kind, group, meaningKey) =>
                d.Add(new Def { Path = path, Name = name, Values = values == null ? null : values.Split('|'), Kind = kind, Group = group, MeaningKey = meaningKey });
            const PolicyKind P = PolicyKind.Problem, T = PolicyKind.Tweak, C = PolicyKind.Covered;

            // Signs of malware / blocked system tools
            add(Cvp + "System", "DisableTaskMgr", "1", P, "pol.tools.blocked", "policy.DisableTaskMgr");
            add(Cvp + "System", "DisableRegistryTools", "1|2", P, "pol.tools.blocked", "policy.DisableRegistryTools");
            add(Pol + @"Windows\System", "DisableCMD", "1|2", P, "pol.tools.blocked", "policy.DisableCMD");
            add(Cvp + "Explorer", "NoFolderOptions", "1", P, "pol.tools.blocked", "policy.NoFolderOptions");
            add(Cvp + "Explorer", "NoControlPanel", "1", P, "pol.user.restricted", "policy.NoControlPanel");
            add(Cvp + "Explorer", "NoRun", "1", P, "pol.user.restricted", "policy.NoRun");
            add(Cvp + "Explorer", "DisallowRun", "1", P, "pol.user.restricted", "policy.DisallowRun");
            add(Cvp + "System", "DisableChangePassword", "1", P, "pol.user.restricted", "policy.DisableChangePassword");
            add(Cvp + "System", "DisableLockWorkstation", "1", P, "pol.user.restricted", "policy.DisableLockWorkstation");
            add(Pol + @"Windows\Installer", "AlwaysInstallElevated", "1", P, "pol.installer.elevated", "policy.AlwaysInstallElevated");

            // Microsoft Defender
            add(Pol + "Windows Defender", "DisableAntiSpyware", "1", P, "pol.defender.off", "policy.DisableAntiSpyware");
            add(Pol + "Windows Defender", "DisableAntiVirus", "1", P, "pol.defender.off", "policy.DisableAntiVirus");
            add(Pol + "Windows Defender", "DisableRoutinelyTakingAction", "1", P, "pol.defender.off", "policy.DisableRoutinelyTakingAction");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring", "1", P, "pol.defender.off", "policy.DisableRealtimeMonitoring");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableBehaviorMonitoring", "1", P, "pol.defender.off", "policy.DisableBehaviorMonitoring");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableOnAccessProtection", "1", P, "pol.defender.off", "policy.DisableOnAccessProtection");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableIOAVProtection", "1", P, "pol.defender.off", "policy.DisableIOAVProtection");
            add(Pol + @"Windows Defender\Real-Time Protection", "DisableScanOnRealtimeEnable", "1", P, "pol.defender.off", "policy.DisableScanOnRealtimeEnable");
            add(Pol + @"Windows Defender\Spynet", "SpynetReporting", "0", P, "pol.defender.off", "policy.SpynetReporting");
            add(Pol + @"Windows Defender\Spynet", "SubmitSamplesConsent", "2", T, null, "policy.SubmitSamplesConsent");
            add(Pol + @"Windows Defender Security Center\Virus and threat protection", "UILockdown", "1", P, "pol.defender.off", "policy.UILockdown");
            add(Pol + @"Windows Defender Security Center\Notifications", "DisableNotifications", "1", T, null, "policy.DisableNotifications");
            add(Pol + @"Windows Defender\Exclusions\Paths", null, null, C, null, "policy.defenderExclusions");
            add(Pol + @"Windows Defender\Exclusions\Processes", null, null, C, null, "policy.defenderExclusions");
            add(Pol + @"Windows Defender\Exclusions\Extensions", null, null, C, null, "policy.defenderExclusions");

            // SmartScreen
            add(Pol + @"Windows\System", "EnableSmartScreen", "0", P, "pol.smartscreen.off", "policy.EnableSmartScreen");
            add(Pol + "Edge", "SmartScreenEnabled", "0", P, "pol.smartscreen.off", "policy.SmartScreenEnabled");
            add(Pol + @"MicrosoftEdge\PhishingFilter", "EnabledV9", "0", P, "pol.smartscreen.off", "policy.EnabledV9");

            // Windows Update
            add(Pol + @"Windows\WindowsUpdate\AU", "NoAutoUpdate", "1", P, "pol.updates.off", "policy.NoAutoUpdate");
            add(Pol + @"Windows\WindowsUpdate", "DisableWindowsUpdateAccess", "1", P, "pol.updates.off", "policy.DisableWindowsUpdateAccess");
            add(Pol + @"Windows\WindowsUpdate", "DoNotConnectToWindowsUpdateInternetLocations", "1", P, "pol.updates.off", "policy.DoNotConnectToWindowsUpdateInternetLocations");
            add(Pol + @"Windows\WindowsUpdate", "SetDisableUXWUAccess", "1", P, "pol.updates.off", "policy.SetDisableUXWUAccess");
            add(Pol + @"Windows\WindowsUpdate", "WUServer", null, P, "pol.updates.wsus", "policy.WUServer");
            add(Pol + @"Windows\WindowsUpdate\AU", "UseWUServer", "1", C, null, "policy.UseWUServer");
            add(Pol + @"Windows\WindowsUpdate\AU", "AUOptions", null, C, null, "policy.AUOptions");
            add(Pol + @"Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", "1", T, null, "policy.ExcludeWUDriversInQualityUpdate");
            add(Pol + @"Windows\WindowsUpdate", "TargetReleaseVersion", "1", T, null, "policy.TargetReleaseVersion");
            add(Pol + @"Windows\WindowsUpdate", "TargetReleaseVersionInfo", null, T, null, "policy.TargetReleaseVersionInfo");
            add(Pol + @"Windows\WindowsUpdate", "ProductVersion", null, T, null, "policy.ProductVersion");
            add(Pol + @"Windows\WindowsUpdate", "DeferFeatureUpdates", "1", T, null, "policy.DeferFeatureUpdates");
            add(Pol + @"Windows\DeliveryOptimization", "DODownloadMode", "0|99|100", T, null, "policy.DODownloadMode");

            // Firewall
            foreach (var profile in new[] { "DomainProfile", "StandardProfile", "PublicProfile" })
                add(Pol + @"WindowsFirewall\" + profile, "EnableFirewall", "0", P, "pol.firewall.off", "policy.EnableFirewall." + profile);

            // System restore
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableSR", "1", P, "pol.restore.off", "policy.DisableSR");
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore", "DisableConfig", "1", P, "pol.restore.off", "policy.DisableConfig");

            // Remote access
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "UserAuthentication", "0", P, "pol.remote.weak", "policy.UserAuthentication");
            add(Cvp + "System", "LocalAccountTokenFilterPolicy", "1", P, "pol.remote.weak", "policy.LocalAccountTokenFilterPolicy");
            add(@"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services", "fDenyTSConnections", null, C, null, "policy.fDenyTSConnections");

            // Assessed in other sections
            add(Cvp + "System", "EnableLUA", "0", C, null, "policy.EnableLUA");
            add(Cvp + "System", "ConsentPromptBehaviorAdmin", "0", C, null, "policy.ConsentPromptBehaviorAdmin");
            add(Cvp + "Explorer", "NoDriveTypeAutoRun", null, C, null, "policy.NoDriveTypeAutoRun");
            add(Pol + @"Google\Chrome\ExtensionInstallForcelist", null, null, C, null, "policy.forcedExtension");
            add(Pol + @"Edge\ExtensionInstallForcelist", null, null, C, null, "policy.forcedExtension");
            add(@"SOFTWARE\Policies\Google\Chrome\ExtensionInstallForcelist", null, null, C, null, "policy.forcedExtension");

            // Tweaks: features, AI, telemetry, ads
            add(Pol + @"Windows\WindowsAI", "DisableAIDataAnalysis", "1", T, null, "policy.DisableAIDataAnalysis");
            add(Pol + @"Windows\WindowsAI", "AllowRecallEnablement", "0", T, null, "policy.AllowRecallEnablement");
            add(Pol + @"Windows\WindowsAI", "TurnOffSavingSnapshots", "1", T, null, "policy.TurnOffSavingSnapshots");
            add(Pol + @"Windows\WindowsAI", "DisableClickToDo", "1", T, null, "policy.DisableClickToDo");
            add(Pol + @"Windows\WindowsAI", "DisableSettingsAgent", "1", T, null, "policy.DisableSettingsAgent");
            add(Pol + @"Windows\WindowsCopilot", "TurnOffWindowsCopilot", "1", T, null, "policy.TurnOffWindowsCopilot");
            add(Pol + @"Windows\Windows Search", "AllowCortana", "0", T, null, "policy.AllowCortana");
            add(Pol + @"Windows\Windows Search", "DisableWebSearch", "1", T, null, "policy.DisableWebSearch");
            add(Pol + @"Windows\Windows Search", "ConnectedSearchUseWeb", "0", T, null, "policy.ConnectedSearchUseWeb");
            add(Pol + @"Windows\Windows Search", "AllowSearchToUseLocation", "0", T, null, "policy.AllowSearchToUseLocation");
            add(Pol + @"Windows\Explorer", "HideRecommendedSection", "1", T, null, "policy.HideRecommendedSection");
            add(Pol + @"Windows\Explorer", "DisableSearchBoxSuggestions", "1", T, null, "policy.DisableSearchBoxSuggestions");
            add(Pol + @"Windows\Explorer", "DisableNotificationCenter", "1", T, null, "policy.DisableNotificationCenter");
            add(Pol + @"Windows\GameDVR", "AllowGameDVR", "0", T, null, "policy.AllowGameDVR");
            add(Pol + @"Windows\DataCollection", "AllowTelemetry", "0|1", T, null, "policy.AllowTelemetry");
            add(Pol + @"Windows\AdvertisingInfo", "DisabledByGroupPolicy", "1", T, null, "policy.DisabledByGroupPolicy");
            add(Pol + @"Windows\CloudContent", "DisableWindowsConsumerFeatures", "1", T, null, "policy.DisableWindowsConsumerFeatures");
            add(Pol + @"Windows\CloudContent", "DisableSoftLanding", "1", T, null, "policy.DisableSoftLanding");
            add(Pol + @"Windows\CloudContent", "DisableCloudOptimizedContent", "1", T, null, "policy.DisableCloudOptimizedContent");
            add(Pol + @"Windows\CloudContent", "DisableWindowsSpotlightFeatures", "1", T, null, "policy.DisableWindowsSpotlightFeatures");
            add(Pol + @"Windows\OneDrive", "DisableFileSyncNGSC", "1", T, null, "policy.DisableFileSyncNGSC");
            add(Pol + @"Windows\System", "EnableActivityFeed", "0", T, null, "policy.EnableActivityFeed");
            add(Pol + @"Windows\System", "PublishUserActivities", "0", T, null, "policy.PublishUserActivities");
            add(Pol + @"Windows\System", "UploadUserActivities", "0", T, null, "policy.UploadUserActivities");
            add(Pol + @"Windows\System", "AllowClipboardHistory", "0", T, null, "policy.AllowClipboardHistory");
            add(Pol + @"Windows\Windows Feeds", "EnableFeeds", "0", T, null, "policy.EnableFeeds");
            add(Pol + "Dsh", "AllowNewsAndInterests", "0", T, null, "policy.AllowNewsAndInterests");
            add(Pol + @"Windows\Windows Chat", "ChatIcon", "3", T, null, "policy.ChatIcon");
            add(Pol + @"Windows\PowerShell", "EnableScripts", "1", T, null, "policy.EnableScripts");
            add(Cvp + "System", "PromptOnSecureDesktop", "0", T, null, "policy.PromptOnSecureDesktop");

            return d.ToArray();
        }

        public static PolicyGroup Group(string id)
        {
            return Groups.FirstOrDefault(g => g.Id == id);
        }

        /// <summary>Interprets the "entries" list of the policies section, in the same order; meanings in the language.</summary>
        public static List<PolicyItem> Classify(IEnumerable<object> entries, string lang = "uk")
        {
            var result = new List<PolicyItem>();
            foreach (var e in entries)
            {
                var item = new PolicyItem
                {
                    Key = Facts.Str(e, "key") ?? "",
                    Name = Facts.Str(e, "name") ?? "",
                    Value = Facts.Str(e, "value") ?? "",
                };
                var rel = Relative(item.Key);
                if (item.Name.Length == 0 && item.Value.Length == 0) item.Kind = PolicyKind.Empty;
                else
                {
                    var def = Defs.FirstOrDefault(x => string.Equals(x.Path, rel, StringComparison.OrdinalIgnoreCase)
                        && (x.Name == null || string.Equals(x.Name, item.Name, StringComparison.OrdinalIgnoreCase)));
                    if (def == null)
                        item.Kind = rel.StartsWith(Cvp, StringComparison.OrdinalIgnoreCase) ? PolicyKind.Standard : PolicyKind.Unknown;
                    else if (def.Values == null ? item.Value.Trim().Length > 0 : def.Values.Contains(item.Value.Trim()))
                    {
                        item.Kind = def.Kind;
                        item.Group = def.Kind == PolicyKind.Problem ? def.Group : null;
                        item.Meaning = Texts.Get(lang, def.MeaningKey);
                    }
                    else
                    {
                        item.Kind = PolicyKind.Default;
                        item.Meaning = Texts.Get(lang, "policy.default");
                    }
                }
                result.Add(item);
            }
            return result;
        }

        /// <summary>"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\..." → "SOFTWARE\Policies\...".</summary>
        private static string Relative(string key)
        {
            var i = key.IndexOf('\\');
            return i >= 0 ? key.Substring(i + 1) : key;
        }

        /// <summary>Row for a findings evidence table.</summary>
        public static Dictionary<string, object> Row(PolicyItem i, string lang = "uk")
        {
            return new Dictionary<string, object>
            {
                { Texts.Get(lang, "policy.col.meaning"), i.Meaning },
                { Texts.Get(lang, "report.tech.policies.col.name"), i.Name },
                { Texts.Get(lang, "report.tech.policies.col.value"), i.Value },
                { Texts.Get(lang, "report.tech.policies.col.key"), i.Key },
            };
        }
    }
}
