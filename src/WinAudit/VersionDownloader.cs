using System;
using System.IO;
using System.Net;
using System.Text;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>The only network request of WinAudit: one GET of the signed version table, without parameters.
    /// Called only when OnlineVersionPolicy allows it (Pro, setting on, software section in the scan).</summary>
    internal static class VersionDownloader
    {
        public const int TimeoutMs = 5000;
        public const int MaxBytes = 1024 * 1024;

        /// <summary>The file text; throws on any network error, a non-200 answer or a file over 1 MB.</summary>
        public static string Download()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(VersionKeys.Url);
            req.Method = "GET";
            req.Timeout = TimeoutMs;
            req.ReadWriteTimeout = TimeoutMs;
            req.AllowAutoRedirect = false;
            req.UserAgent = "WinAudit";
            var proxy = WebRequest.GetSystemWebProxy();
            proxy.Credentials = CredentialCache.DefaultCredentials;
            req.Proxy = proxy;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                if (resp.StatusCode != HttpStatusCode.OK) throw new WebException("HTTP " + (int)resp.StatusCode);
                if (resp.ContentLength > MaxBytes) throw new WebException("version table too large");
                using (var s = resp.GetResponseStream())
                using (var ms = new MemoryStream())
                {
                    var buf = new byte[16 * 1024];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        ms.Write(buf, 0, n);
                        if (ms.Length > MaxBytes) throw new WebException("version table too large");
                    }
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
        }

        /// <summary>The table built into the exe at release, or null in a local build without it.</summary>
        public static string Embedded()
        {
            using (var s = typeof(VersionDownloader).Assembly.GetManifestResourceStream("Versions.json"))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }
    }
}
