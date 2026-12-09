using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using WinAudit.Core;
using Xunit;

public class OrchestratorTests
{
    sealed class FakeCheck : ICheck
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);
        public Func<CancellationToken, string> Body;
        public bool Ran;
        public string Run(ScanOptions options, CancellationToken ct) { Ran = true; return Body(ct); }
    }

    static FakeCheck Fake(string id, int sleepMs = 0, int timeoutMs = 5000, Func<CancellationToken, string> body = null) => new FakeCheck
    {
        Id = id,
        Title = SectionCatalog.Find(id)?.Title ?? id,
        Timeout = TimeSpan.FromMilliseconds(timeoutMs),
        Body = body ?? (ct => { if (sleepMs > 0) Thread.Sleep(sleepMs); return "{\"section\":\"" + id + "\",\"data\":{\"x\":1}}"; })
    };

    static ScanOptions Opts() => new ScanOptions();

    [Fact]
    public void Run_SectionExceedsTimeout_MarkedFailedAndOthersContinue()
    {
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("license", sleepMs: 2000, timeoutMs: 200), Fake("network") }, Opts(), "PC", "1.0", null, CancellationToken.None);
        Assert.False(r.Get("license").Ok);
        Assert.Equal("Перевищено час очікування", r.Get("license").Error);
        Assert.True(r.Get("network").Ok);
        Assert.True(r.Get("license").DurationMs < 1500);
    }

    [Fact]
    public void Run_EnglishScan_ErrorsInEnglishAndLanguageRecorded()
    {
        var cts = new CancellationTokenSource(); cts.Cancel();
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("network") }, new ScanOptions { Language = "en" }, "PC", "1.0", null, cts.Token);
        Assert.Equal("Scan cancelled", r.Get("network").Error);
        Assert.Equal("en", r.Language);
        var t = ScanOrchestrator.Run(new ICheck[] { Fake("license", sleepMs: 2000, timeoutMs: 200) }, new ScanOptions { Language = "en" }, "PC", "1.0", null, CancellationToken.None);
        Assert.Equal("Timed out", t.Get("license").Error);
        Assert.Null(ScanOrchestrator.Run(new ICheck[0], Opts(), "PC", "1.0", null, CancellationToken.None).Language);
    }

    [Fact]
    public void Run_EnglishScan_BrokenCheckOutputExplainedInEnglish()
    {
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("network", body: ct => "{\"section\":\"network\"}") }, new ScanOptions { Language = "en" }, "PC", "1.0", null, CancellationToken.None);
        Assert.Equal("The check returned invalid JSON: no data object", r.Sections.Single().Error);
    }

    [Fact]
    public void Run_TimeoutCancelsCheckToken()
    {
        var cancelled = new ManualResetEventSlim();
        var c = Fake("license", timeoutMs: 100, body: ct => { ct.WaitHandle.WaitOne(3000); if (ct.IsCancellationRequested) cancelled.Set(); return "{}"; });
        ScanOrchestrator.Run(new ICheck[] { c }, Opts(), "PC", "1.0", null, CancellationToken.None);
        Assert.True(cancelled.Wait(2000));
    }

    [Fact]
    public void Run_CheckThrows_MarkedFailedWithMessage()
    {
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("license", body: ct => throw new InvalidOperationException("WMI не відповідає")), Fake("network") },
            Opts(), "PC", "1.0", null, CancellationToken.None);
        Assert.False(r.Get("license").Ok);
        Assert.Equal("WMI не відповідає", r.Get("license").Error);
        Assert.True(r.Get("network").Ok);
    }

    [Fact]
    public void Run_InvalidJson_MarkedFailed()
    {
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("system", body: ct => "oops") }, Opts(), "PC", "1.0", null, CancellationToken.None);
        Assert.False(r.Get("system").Ok);
        Assert.Equal("Захист системи", r.Get("system").Title);
    }

    [Fact]
    public void Run_UsesCheckIdAndTitle()
    {
        var r = ScanOrchestrator.Run(new ICheck[] { Fake("network", body: ct => "{\"section\":\"other\",\"data\":{}}") }, Opts(), "PC", "1.0", null, CancellationToken.None);
        Assert.Equal("network", r.Sections[0].Section);
        Assert.Equal("Мережа та віддалений доступ", r.Sections[0].Title);
        Assert.Equal("PC", r.MachineName);
        Assert.Equal("1.0", r.AppVersion);
    }

    [Fact]
    public void Run_UserCancels_StopsAfterCurrent()
    {
        var cts = new CancellationTokenSource();
        var third = Fake("firewall");
        var checks = new ICheck[]
        {
            Fake("license"),
            Fake("protection", body: ct => { cts.Cancel(); Thread.Sleep(300); return "{\"section\":\"protection\",\"data\":{}}"; }),
            third
        };
        var r = ScanOrchestrator.Run(checks, Opts(), "PC", "1.0", null, cts.Token);
        Assert.True(r.Get("license").Ok);
        Assert.True(r.Get("protection").Ok); // spec: Cancel stops after the current section
        Assert.False(third.Ran);
        Assert.True(r.Cancelled);
        // sections that never ran must read "could not check", not vanish (spec §6)
        Assert.False(r.Get("firewall").Ok);
        Assert.Equal("Перевірку скасовано", r.Get("firewall").Error);
        Assert.Equal("Брандмауер", r.Get("firewall").Title);
    }

    [Fact]
    public void Run_ReportsProgressForEachSection()
    {
        var seen = new List<string>();
        var p = new SyncProgress(x => seen.Add(x.Index + "/" + x.Total + " " + x.Title));
        ScanOrchestrator.Run(new ICheck[] { Fake("license"), Fake("network") }, Opts(), "PC", "1.0", p, CancellationToken.None);
        Assert.Equal(new[] { "1/2 Ліцензія та активатори", "2/2 Мережа та віддалений доступ" }, seen);
    }

    sealed class SyncProgress : IProgress<ScanProgress>
    {
        readonly Action<ScanProgress> _a; public SyncProgress(Action<ScanProgress> a) { _a = a; }
        public void Report(ScanProgress value) => _a(value);
    }
}
