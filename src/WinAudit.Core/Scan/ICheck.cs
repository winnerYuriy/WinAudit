using System;
using System.Threading;

namespace WinAudit.Core
{
    /// <summary>One audit section. Run returns the check's JSON line: {"section":"id","data":{...}}.</summary>
    public interface ICheck
    {
        string Id { get; }
        string Title { get; }
        TimeSpan Timeout { get; }
        string Run(ScanOptions options, CancellationToken ct);
    }

    public sealed class ScanProgress
    {
        public int Index;
        public int Total;
        public string Title;
    }
}
