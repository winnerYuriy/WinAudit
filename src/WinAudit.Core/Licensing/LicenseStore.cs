using System;
using System.IO;

namespace WinAudit.Core
{
    /// <summary>Where the license file lives: %APPDATA%\WinAudit\license.key, or next to the exe.</summary>
    public static class LicenseStore
    {
        public const string FileName = "license.key";

        /// <summary>Path of the license file in use (%APPDATA% first, then next to the exe), or null.</summary>
        public static string Find(string appDataDir, string exeDir)
        {
            foreach (var path in new[] { Path.Combine(appDataDir ?? "", SettingsStore.AppFolder, FileName), Path.Combine(exeDir ?? "", FileName) })
                if (File.Exists(path)) return path;
            return null;
        }

        public static string Load(string appDataDir, string exeDir)
        {
            var path = Find(appDataDir, exeDir);
            if (path == null) return null;
            try { return File.ReadAllText(path); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        /// <summary>A file that does not work on this PC never replaces one that does (a wrong attachment must not cost Pro).</summary>
        public static bool ShouldInstall(LicenseCheck current, LicenseCheck candidate)
        {
            return (candidate != null && candidate.IsPro) || current == null || !current.IsPro;
        }

        public static string Install(string sourcePath, string appDataDir)
        {
            var dir = Path.Combine(appDataDir, SettingsStore.AppFolder);
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, FileName);
            if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, target, true);
            return target;
        }
    }
}
