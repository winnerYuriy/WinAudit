using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinAudit.Core;

namespace WinAudit
{
    internal sealed class ScanOutcome
    {
        public ScanResult Scan;
        public List<Finding> Findings;
        public string Rating;
        public string ReportFolder;
        public string ClientReportPath;
        public string TechReportPath;
        public string DesktopCopyPath;
        public ReportContext Context;
        public bool ClientReport;
        public bool TechReport;
    }

    /// <summary>Shared by the window and the command line: checks → rules → reports on disk.</summary>
    internal static class ScanService
    {
        public static ScanOutcome Run(ScanOptions o, bool shortReport, bool detailedReport, string outDirOverride,
                                      bool copyShortToDesktop, IProgress<ScanProgress> p, CancellationToken ct)
        {
            var lang = AppInfo.Lang;
            o.Language = lang;
            var checks = SectionCatalog.All.Where(s => o.Sections.Contains(s.Id)).Select(s => (ICheck)new PowerShellCheck(s, o)).ToList();
            var settings = SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir);
            var license = LicenseService.Current;
            bool pro = license.IsPro;
            // The version table is picked while the checks run; the network is used only in Pro with the setting on.
            bool online = OnlineVersionPolicy.Allowed(pro, settings.OnlineVersionCheck, o.Sections);
            var versions = Task.Run(() => VersionTableChooser.Choose(VersionDownloader.Embedded(), online ? (Func<string>)VersionDownloader.Download : null,
                                                                       VersionKeys.PublicKey, DateTime.UtcNow));
            var scan = ScanOrchestrator.Run(checks, o, Environment.MachineName, AppInfo.Version, p, ct);
            if (o.Sections.Contains("software")) scan.Versions = versions.Result;
            var findings = RulesEngine.Evaluate(scan, DateTime.Now, lang);
            bool detailed = detailedReport && pro;   // the detailed report and data.json are WinAudit Pro only
            var ctx = new ReportContext
            {
                Settings = settings,
                AppVersion = AppInfo.Version,
                AnonymizeMachine = settings.AnonymizeMachineName,
                IsPro = pro,
                LicensedTo = pro ? license.Data.Name : null,
                Guides = pro ? LicenseService.Guides() : RemediationPack.Empty,
                Lang = lang,
            };
            var outcome = new ScanOutcome { Scan = scan, Findings = findings, Rating = RulesEngine.OverallRating(findings), Context = ctx, ClientReport = shortReport, TechReport = detailed };

            var baseDir = !string.IsNullOrWhiteSpace(outDirOverride) ? Path.GetFullPath(outDirOverride)
                        : !string.IsNullOrWhiteSpace(settings.ReportsFolder) ? settings.ReportsFolder
                        : AppInfo.ExeDir;
            var folderName = ReportWriter.FolderName(ctx.MachineLabel(scan).Replace("*", "x"), scan.StartedAt, null);
            var bundle = new ReportBundle
            {
                ClientHtml = shortReport ? ClientReportBuilder.Build(scan, ctx) : null,
                TechHtml = detailed ? TechReportBuilder.Build(scan, ctx) : null,
                DataJson = pro ? Json.Serialize(scan, indented: true) : null
            };
            outcome.ReportFolder = ReportWriter.Write(bundle, folderName, baseDir, AppInfo.DesktopDir, lang);
            if (shortReport) outcome.ClientReportPath = Path.Combine(outcome.ReportFolder, ReportWriter.ClientFileName(lang));
            if (detailed) outcome.TechReportPath = Path.Combine(outcome.ReportFolder, ReportWriter.TechFileName(lang));
            if (shortReport && copyShortToDesktop)
            {
                try { outcome.DesktopCopyPath = ReportWriter.CopyClientToDesktop(outcome.ClientReportPath, AppInfo.DesktopDir, folderName, lang); }
                catch (Exception) { /* the report itself is already saved */ }
            }
            return outcome;
        }
    }
}
