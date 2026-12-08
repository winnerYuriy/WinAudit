namespace WinAudit.Core
{
    /// <summary>Where reports go and how the window looks. Contacts and logo of v0.1.x are no longer read
    /// and disappear from settings.json at the next save.</summary>
    public sealed class AppSettings
    {
        public string ReportsFolder = "";
        public bool AnonymizeMachineName;
        /// <summary>Window theme: ThemeChoice.System, Light or Dark.</summary>
        public string Theme = ThemeChoice.System;
    }
}
