namespace WinAudit.Core
{
    public sealed class ReportContext
    {
        public string ClientName;
        public string TechComment;
        public AppSettings Settings = new AppSettings();
        public string AppVersion;
        public bool AnonymizeMachine;
        /// <summary>WinAudit Pro: detailed report with "Як виправити" guides.</summary>
        public bool IsPro;
        /// <summary>License holder shown at the bottom of the detailed report.</summary>
        public string LicensedTo;
        public RemediationPack Guides = RemediationPack.Empty;
        /// <summary>Report language: "uk" or "en".</summary>
        public string Lang = LanguageChoice.Uk;

        public string MachineLabel(ScanResult scan)
        {
            return AnonymizeMachine ? Texts.Get(Lang, "report.machine.anon") : (scan.MachineName ?? "");
        }
    }
}
