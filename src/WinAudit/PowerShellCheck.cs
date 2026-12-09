using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Management.Automation;
using System.Management.Automation.Runspaces;
using System.Text;
using System.Threading;
using WinAudit.Core;

namespace WinAudit
{
    /// <summary>Runs one embedded checks/*.ps1 in an in-process Windows PowerShell runspace (no powershell.exe).</summary>
    internal sealed class PowerShellCheck : ICheck
    {
        private readonly SectionInfo _info;
        private readonly string _lang;
        private readonly TimeSpan _timeout;

        public PowerShellCheck(SectionInfo info, ScanOptions options)
        {
            _info = info;
            _lang = options.Language;
            if (info.Id == "updates" && options.SearchPendingUpdates) _timeout = TimeSpan.FromSeconds(300);
            else if (info.Id == "autostart") _timeout = TimeSpan.FromSeconds(120);
            else _timeout = TimeSpan.FromSeconds(60);
        }

        public string Id { get { return _info.Id; } }
        public string Title { get { return _info.TitleIn(_lang); } }
        public TimeSpan Timeout { get { return _timeout; } }

        public static string LoadScript(string name)
        {
            using (var s = typeof(PowerShellCheck).Assembly.GetManifestResourceStream("Checks." + name + ".ps1"))
            {
                if (s == null) throw new InvalidOperationException(AppInfo.T("check.noscript", name));
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        public string Run(ScanOptions options, CancellationToken ct)
        {
            var script = LoadScript("_common") + "\n" + LoadScript(_info.Id);
            var iss = InitialSessionState.CreateDefault();
            iss.ExecutionPolicy = Microsoft.PowerShell.ExecutionPolicy.Bypass;
            var rs = RunspaceFactory.CreateRunspace(iss);
            PowerShell ps = null;
            bool abandoned = false;
            try
            {
                rs.Open();
                rs.SessionStateProxy.SetVariable("AuditOptions", new Hashtable { { "SearchPendingUpdates", options.SearchPendingUpdates } });
                ps = PowerShell.Create();
                ps.Runspace = rs;
                ps.AddScript(script);
                var async = ps.BeginInvoke();
                WaitHandle.WaitAny(new[] { async.AsyncWaitHandle, ct.WaitHandle });
                if (!async.IsCompleted)
                {
                    // BeginStop: a pipeline stuck in a native/COM call cannot be stopped, and the synchronous
                    // Stop()/Dispose() would block this thread forever. The stuck pipeline is abandoned.
                    try { ps.BeginStop(null, null); } catch (Exception) { }
                    abandoned = true;
                    throw new OperationCanceledException(ct);
                }
                var output = ps.EndInvoke(async);
                var line = output.Where(o => o != null).Select(o => o.ToString()).LastOrDefault(s => s.TrimStart().StartsWith("{", StringComparison.Ordinal));
                if (line != null) return line;
                var err = ps.Streams.Error.Count > 0 ? ps.Streams.Error[0].ToString() : Texts.Get(options.Language, "check.nodata");
                throw new InvalidOperationException(err);
            }
            finally
            {
                if (!abandoned)
                {
                    if (ps != null) ps.Dispose();
                    rs.Dispose();
                }
            }
        }
    }
}
