namespace WinAudit.Core
{
    /// <summary>Technician settings shown in reports (contacts, logo) and where reports go.</summary>
    public sealed class AppSettings
    {
        public string ServiceName = "";
        public string TechnicianName = "";
        public string Phone = "";
        public string Email = "";
        public string Website = "";
        public string LogoBase64 = "";
        public string LogoMime = "";
        public string ReportsFolder = "";
        public bool AnonymizeMachineName;
        /// <summary>Window theme: ThemeChoice.System, Light or Dark.</summary>
        public string Theme = ThemeChoice.System;
    }
}
