namespace WinAudit.Core
{
    public sealed class ReportContext
    {
        public string ClientName;
        public string TechComment;
        public AppSettings Settings = new AppSettings();
        public string AppVersion;
        public bool AnonymizeMachine;

        public string MachineLabel(ScanResult scan)
        {
            return AnonymizeMachine ? "ПК-****" : (scan.MachineName ?? "");
        }
    }
}
