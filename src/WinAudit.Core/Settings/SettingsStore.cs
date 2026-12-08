using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WinAudit.Core
{
    /// <summary>settings.json next to the exe, or %APPDATA%\WinAudit\settings.json when the exe folder is read-only.
    /// Settings saved by v0.1.x (before the rename) to %APPDATA%\AuditApp are still read.</summary>
    public static class SettingsStore
    {
        public const string FileName = "settings.json";
        public const string AppFolder = "WinAudit";
        private const string LegacyAppFolder = "AuditApp";

        public static AppSettings Load(string exeDir, string appDataDir)
        {
            foreach (var path in new[] { Path.Combine(exeDir ?? "", FileName), Path.Combine(appDataDir ?? "", AppFolder, FileName), Path.Combine(appDataDir ?? "", LegacyAppFolder, FileName) })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var d = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d == null) return new AppSettings();
                    return new AppSettings
                    {
                        ServiceName = Facts.Str(d, "serviceName") ?? "",
                        TechnicianName = Facts.Str(d, "technicianName") ?? "",
                        Phone = Facts.Str(d, "phone") ?? "",
                        Email = Facts.Str(d, "email") ?? "",
                        Website = Facts.Str(d, "website") ?? "",
                        LogoBase64 = Facts.Str(d, "logoBase64") ?? "",
                        LogoMime = Facts.Str(d, "logoMime") ?? "",
                        ReportsFolder = Facts.Str(d, "reportsFolder") ?? "",
                        AnonymizeMachineName = Facts.Bool(d, "anonymizeMachineName") == true,
                        Theme = ThemeChoice.Normalize(Facts.Str(d, "theme"))
                    };
                }
                catch (Exception)
                {
                    return new AppSettings();
                }
            }
            return new AppSettings();
        }

        /// <summary>Saves next to the exe; falls back to %APPDATA%\WinAudit. Returns the path written.</summary>
        public static string Save(AppSettings s, string exeDir, string appDataDir)
        {
            var json = Json.Serialize(new Dictionary<string, object>
            {
                { "serviceName", s.ServiceName ?? "" },
                { "technicianName", s.TechnicianName ?? "" },
                { "phone", s.Phone ?? "" },
                { "email", s.Email ?? "" },
                { "website", s.Website ?? "" },
                { "logoBase64", s.LogoBase64 ?? "" },
                { "logoMime", s.LogoMime ?? "" },
                { "reportsFolder", s.ReportsFolder ?? "" },
                { "anonymizeMachineName", s.AnonymizeMachineName },
                { "theme", ThemeChoice.Normalize(s.Theme) },
            }, indented: true);
            var primary = Path.Combine(exeDir ?? "", FileName);
            try
            {
                File.WriteAllText(primary, json, new UTF8Encoding(false));
                return primary;
            }
            catch (Exception)
            {
                var dir = Path.Combine(appDataDir, AppFolder);
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, FileName);
                File.WriteAllText(path, json, new UTF8Encoding(false));
                return path;
            }
        }
    }
}
