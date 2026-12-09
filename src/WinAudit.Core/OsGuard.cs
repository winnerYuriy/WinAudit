namespace WinAudit.Core
{
    public static class OsGuard
    {
        /// <summary>The Ukrainian text of "os.unsupported".</summary>
        public const string UnsupportedMessage = "Ця версія Windows не підтримується і більше не отримує оновлень безпеки.";

        public static string Message(string lang) { return Texts.Get(lang, "os.unsupported"); }

        /// <summary>Windows 10 and 11 report CurrentMajorVersionNumber = 10; older versions have no such value.</summary>
        public static bool IsSupported(int? currentMajorVersionNumber)
        {
            return currentMajorVersionNumber.HasValue && currentMajorVersionNumber.Value >= 10;
        }
    }
}
