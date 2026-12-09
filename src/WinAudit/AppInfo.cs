using System;
using System.IO;
using System.Reflection;
using WinAudit.Core;

namespace WinAudit
{
    internal static class AppInfo
    {
        /// <summary>Language of the windows, messages and reports ("uk"/"en"); set at start-up and after the settings change.</summary>
        public static string Lang = LanguageChoice.Uk;

        /// <summary>Language for a choice ("auto"/"uk"/"en"): "auto" follows the Windows display language.</summary>
        public static string ResolveLang(string choice)
        {
            return LanguageChoice.Resolve(choice, System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        }

        /// <summary>A text of the catalog in the current language.</summary>
        public static string T(string key, params object[] args)
        {
            return Texts.Get(Lang, key, args);
        }

        public static string Version
        {
            get
            {
                var attr = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                    typeof(AppInfo).Assembly, typeof(AssemblyInformationalVersionAttribute));
                var v = attr != null ? attr.InformationalVersion : typeof(AppInfo).Assembly.GetName().Version.ToString();
                var plus = v.IndexOf('+');
                return plus > 0 ? v.Substring(0, plus) : v;
            }
        }

        /// <summary>Date the exe was built (assembly metadata "BuildDate"); licenses give Pro to builds up to their updates date.</summary>
        public static DateTime BuildDate
        {
            get
            {
                foreach (AssemblyMetadataAttribute a in Attribute.GetCustomAttributes(typeof(AppInfo).Assembly, typeof(AssemblyMetadataAttribute)))
                {
                    DateTime d;
                    if (a.Key == "BuildDate" && DateTime.TryParseExact(a.Value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                                                       System.Globalization.DateTimeStyles.None, out d))
                        return d;
                }
                return DateTime.Today;
            }
        }

        public static string ExeDir
        {
            get { return Path.GetDirectoryName(typeof(AppInfo).Assembly.Location) ?? Environment.CurrentDirectory; }
        }

        public static string AppDataDir
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); }
        }

        public static string DesktopDir
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
        }
    }
}
