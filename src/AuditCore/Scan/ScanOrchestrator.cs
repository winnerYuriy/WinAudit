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

        /// <summary>Runs checks one after another. A check that throws, returns bad JSON or exceeds its
        /// timeout is marked failed and the scan continues. User cancellation stops the scan; finished
        /// sections stay in the result; the section running at that moment is allowed to finish.</summary>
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
                // The check gets its own token: user cancellation lets the current section finish (spec),
                // only the timeout aborts it.
                var checkCts = new CancellationTokenSource();
                var task = Task.Factory.StartNew(() => check.Run(options, checkCts.Token), CancellationToken.None,
                                                 TaskCreationOptions.LongRunning, TaskScheduler.Default);
                SectionResult section;
                bool finished;
                try
                {
                    finished = task.Wait((int)Math.Min(int.MaxValue, check.Timeout.TotalMilliseconds));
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
                result.Sections.Add(section);
            }
            return result;
        }
    }
}
