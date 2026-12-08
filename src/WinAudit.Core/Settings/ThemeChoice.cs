namespace WinAudit.Core
{
    /// <summary>Window theme chosen in settings: follow Windows, always light or always dark.</summary>
    public static class ThemeChoice
    {
        public const string System = "system";
        public const string Light = "light";
        public const string Dark = "dark";

        public static string Normalize(string value)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            return v == Light || v == Dark ? v : System;
        }

        /// <param name="appsUseLightTheme">HKCU\...\Themes\Personalize\AppsUseLightTheme; null when absent.</param>
        public static bool IsDark(string choice, int? appsUseLightTheme)
        {
            switch (Normalize(choice))
            {
                case Light: return false;
                case Dark: return true;
                default: return appsUseLightTheme == 0;
            }
        }
    }
}
