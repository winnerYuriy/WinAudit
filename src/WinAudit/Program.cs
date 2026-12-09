using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WinAudit.Core;
using Microsoft.Win32;

namespace WinAudit
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);

        [STAThread]
        private static int Main(string[] args)
        {
            var cli = CommandLine.Parse(args);
            if (cli.IsCli) AttachConsole(-1);
            AppInfo.Lang = AppInfo.ResolveLang(cli.Lang ?? SettingsStore.Load(AppInfo.ExeDir, AppInfo.AppDataDir).Language);

            if (!OsGuard.IsSupported(ReadMajorVersion()))
            {
                if (cli.IsCli) { Console.Error.WriteLine(OsGuard.Message(AppInfo.Lang)); return 2; }
                MessageBox.Show(OsGuard.Message(AppInfo.Lang), "WinAudit", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }

            // Environment.Exit ends the process even if a timed-out section is stuck in a native call
            // on a foreground PowerShell pipeline thread (otherwise the exe would stay running and hold the USB stick).
            if (cli.IsCli) Environment.Exit(RunCli(cli));

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            Environment.Exit(0);
            return 0;
        }

        private static int? ReadMajorVersion()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    var v = k != null ? k.GetValue("CurrentMajorVersionNumber") : null;
                    return v is int ? (int?)(int)v : null;
                }
            }
            catch (Exception) { return null; }
        }

        /// <summary>Exit codes: 0 — every section ran; 1 — some sections failed; 2 — bad arguments, unsupported OS or crash.</summary>
        private static int RunCli(CliArgs cli)
        {
            if (cli.Error != null)
            {
                Console.Error.WriteLine(cli.ErrorIn(AppInfo.Lang));
                Console.Error.WriteLine(CommandLine.UsageIn(AppInfo.Lang));
                return 2;
            }
            if (cli.PrintMachineCode)
            {
                if (!LicenseService.MachineCodeAvailable) { Console.Error.WriteLine(LicenseService.MachineCodeText); return 2; }
                Console.WriteLine(LicenseService.MachineCodeText);
                return 0;
            }
            var license = LicenseService.Current;
            if (!license.IsPro && cli.ReportGiven && cli.DetailedReport)
            {
                Console.Error.WriteLine(AppInfo.T("cli.proonly"));
                if (license.Status != LicenseStatus.None) Console.Error.WriteLine(license.Message);
                return 2;
            }
            if (!cli.ShortReport && !license.IsPro) { Console.Error.WriteLine(CommandLine.UsageIn(AppInfo.Lang)); return 2; }
            try
            {
                var progress = new ConsoleProgress();
                var outcome = ScanService.Run(cli.Options, cli.ShortReport, cli.DetailedReport, cli.OutDir, false, progress, CancellationToken.None);
                Console.WriteLine(AppInfo.T("ui.main.rating", Html.RatingLabel(outcome.Rating, AppInfo.Lang)));
                Console.WriteLine(AppInfo.T("cli.reports", outcome.ReportFolder));
                Console.WriteLine(license.Message);
                var failed = outcome.Scan.Sections.Where(s => !s.Ok).ToList();
                foreach (var s in failed) Console.Error.WriteLine(AppInfo.T("cli.failed", s.Section, s.Error));
                return failed.Count == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(AppInfo.T("cli.error", ex));
                return 2;
            }
        }

        private sealed class ConsoleProgress : IProgress<ScanProgress>
        {
            public void Report(ScanProgress value)
            {
                Console.WriteLine("[" + value.Index + "/" + value.Total + "] " + value.Title);
            }
        }
    }
}
