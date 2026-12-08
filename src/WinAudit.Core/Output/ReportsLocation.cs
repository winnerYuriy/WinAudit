using System.IO;

namespace WinAudit.Core
{
    /// <summary>Checks the report folder chosen in settings before a scan starts.</summary>
    public static class ReportsLocation
    {
        /// <summary>Null when reports can go there: an empty setting means "next to the program".
        /// Otherwise the message to show the technician.</summary>
        public static string Problem(string reportsFolder)
        {
            if (string.IsNullOrWhiteSpace(reportsFolder)) return null;
            if (Directory.Exists(reportsFolder.Trim())) return null;
            return "Потрібно вказати шлях збереження звітів.\n\nПапку «" + reportsFolder.Trim() +
                   "» не знайдено на цьому комп'ютері. Виберіть іншу папку в «⚙ Налаштування».";
        }
    }
}
