using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace AuditCore
{
    public static class ScanOrchestrator
    {
        public const string TimeoutError = "Перевищено час очікування";
        public const string CancelledError = "Перевірку скасовано";

        /// <summary>Runs checks one after another. A check that throws, returns bad JSON or exceeds its
        /// timeout is marked failed and the scan continues. User cancellation stops the scan; finished
        /// sections stay in the result.</summary>
        public static ScanResult Run(IList<ICheck> checks, ScanOptions options, string machineName, string appVersion,
                                     IProgress<ScanProgress> progress, CancellationToken ct)
        {
            var result = new ScanResult { MachineName = machineName, StartedAt = DateTime.Now, AppVersion = appVersion };
            for (int i = 0; i < checks.Count; i++)
            {
                if (ct.IsCancellationRequested) { result.Cancelled = true; break; }
                var check = checks[i];
                if (progress != null) progress.Report(new ScanProgress { Index = i + 1, Total = checks.Count, Title = check.Title });

                var sw = Stopwatch.StartNew();
                var checkCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var task = Task.Factory.StartNew(() => check.Run(options, checkCts.Token), CancellationToken.None,
                                                 TaskCreationOptions.LongRunning, TaskScheduler.Default);
                SectionResult section;
                bool finished;
                try
                {
                    finished = task.Wait((int)Math.Min(int.MaxValue, check.Timeout.TotalMilliseconds), ct);
                }
                catch (OperationCanceledException)
                {
                    checkCts.Cancel();
                    result.Sections.Add(SectionResult.Failed(check.Id, check.Title, CancelledError, sw.ElapsedMilliseconds));
                    result.Cancelled = true;
                    break;
                }
                catch (AggregateException ex)
                {
                    var inner = ex.InnerException ?? ex;
                    section = SectionResult.Failed(check.Id, check.Title, inner.Message, sw.ElapsedMilliseconds);
                    result.Sections.Add(section);
                    continue;
                }

                if (!finished)
                {
                    checkCts.Cancel();
                    task.ContinueWith(t => { var _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    section = SectionResult.Failed(check.Id, check.Title, TimeoutError, sw.ElapsedMilliseconds);
                }
                else
                {
                    section = SectionResult.FromCheckOutput(task.Result, check.Title, sw.ElapsedMilliseconds);
                    section.Section = check.Id;
                }
                if (ct.IsCancellationRequested)
                {
                    // Cancelled while this check was finishing: keep a good result, otherwise report the cancel.
                    if (!section.Ok) section = SectionResult.Failed(check.Id, check.Title, CancelledError, sw.ElapsedMilliseconds);
                    result.Sections.Add(section);
                    result.Cancelled = true;
                    break;
                }
                result.Sections.Add(section);
            }
            return result;
        }
    }
}
