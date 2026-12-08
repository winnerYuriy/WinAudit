using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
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
        public static ScanOutcome Run(ScanOptions o, bool client, bool tech, string clientName, string techComment, string outDirOverride,
                                      bool copyClientToDesktop, IProgress<ScanProgress> p, CancellationToken ct)
        {
            var checks = SectionCatalog.All.Where(s => o.Sections.Contains(s.Id)).Select(s => (ICheck)new PowerShellCheck(s, o)).ToList();
            var scan = ScanOrchestrator.Run(checks, o, Environment.MachineName, AppInfo.Version, p, ct);
            var findings = RulesEngine.Evaluate(scan, DateTime.Now);
            var settings = SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir);
            var ctx = new ReportContext
            {
                ClientName = clientName,
                TechComment = techComment,
                Settings = settings,
                AppVersion = AppInfo.Version,
                AnonymizeMachine = settings.AnonymizeMachineName
            };
            var outcome = new ScanOutcome { Scan = scan, Findings = findings, Rating = RulesEngine.OverallRating(findings), Context = ctx, ClientReport = client, TechReport = tech };

            var baseDir = !string.IsNullOrWhiteSpace(outDirOverride) ? Path.GetFullPath(outDirOverride)
                        : !string.IsNullOrWhiteSpace(settings.ReportsFolder) ? settings.ReportsFolder
                        : AppInfo.ExeDir;
            var folderName = ReportWriter.FolderName(ctx.MachineLabel(scan).Replace("*", "x"), scan.StartedAt, clientName);
            var bundle = new ReportBundle
            {
                ClientHtml = client ? ClientReportBuilder.Build(scan, ctx) : null,
                TechHtml = tech ? TechReportBuilder.Build(scan, ctx) : null,
                DataJson = Json.Serialize(scan, indented: true)
            };
            outcome.ReportFolder = ReportWriter.Write(bundle, folderName, baseDir, AppInfo.DesktopDir);
            if (client) outcome.ClientReportPath = Path.Combine(outcome.ReportFolder, ReportWriter.ClientFile);
            if (tech) outcome.TechReportPath = Path.Combine(outcome.ReportFolder, ReportWriter.TechFile);
            if (client && copyClientToDesktop)
            {
                try { outcome.DesktopCopyPath = ReportWriter.CopyClientToDesktop(outcome.ClientReportPath, AppInfo.DesktopDir, folderName); }
                catch (Exception) { /* the report itself is already saved */ }
            }
            return outcome;
        }

        /// <summary>Rebuilds the reports with a new technician comment and overwrites the files.</summary>
        public static void Regenerate(ScanOutcome outcome, string techComment)
        {
            outcome.Context.TechComment = techComment;
            var enc = new System.Text.UTF8Encoding(true);
            if (outcome.ClientReportPath != null)
            {
                var html = ClientReportBuilder.Build(outcome.Scan, outcome.Context);
                File.WriteAllText(outcome.ClientReportPath, html, enc);
                if (outcome.DesktopCopyPath != null) { try { File.WriteAllText(outcome.DesktopCopyPath, html, enc); } catch (Exception) { } }
            }
            if (outcome.TechReportPath != null)
                File.WriteAllText(outcome.TechReportPath, TechReportBuilder.Build(outcome.Scan, outcome.Context), enc);
        }
    }
}
