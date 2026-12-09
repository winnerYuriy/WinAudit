namespace WinAudit.Core
{
    /// <summary>Texts that tell the user how to get, keep and restore the license file.</summary>
    public static class LicenseHelp
    {
        public static string SettingsHint(bool isPro, string storedPath, string lang = "uk")
        {
            if (isPro)
                return Texts.Get(lang, "license.hint.pro", storedPath ?? LicenseStore.FileName, new TextRef("settings.license.savecopy"),
                                 new TextRef("settings.license.load"), ProductInfo.Contacts(lang));
            return Texts.Get(lang, "license.hint.lite", ProductInfo.Contacts(lang));
        }
    }
}
