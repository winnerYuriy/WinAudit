using System;
using System.IO;
using System.Reflection;

namespace WinAudit
{
    internal static class AppInfo
    {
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
