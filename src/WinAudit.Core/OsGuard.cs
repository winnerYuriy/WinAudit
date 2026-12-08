namespace WinAudit.Core
{
    public static class OsGuard
    {
        public const string UnsupportedMessage = "Ця версія Windows не підтримується і більше не отримує оновлень безпеки.";

        /// <summary>Windows 10 and 11 report CurrentMajorVersionNumber = 10; older versions have no such value.</summary>
        public static bool IsSupported(int? currentMajorVersionNumber)
        {
            return currentMajorVersionNumber.HasValue && currentMajorVersionNumber.Value >= 10;
        }
    }
}
