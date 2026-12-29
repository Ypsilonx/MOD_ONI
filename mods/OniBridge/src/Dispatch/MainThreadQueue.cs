using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace OniBridge.Dispatch
{
    /// <summary>
    /// Předává dotazy z vláken HTTP serveru na hlavní vlákno hry. Objekty hry a Unity se smí číst jen tam.
    /// </summary>
    internal sealed class MainThreadQueue
    {
        /// <summary>Kolik ms jednoho snímku smí zabrat vyřizování fronty (jeden dotaz se ale nepřeruší).</summary>
        private const int FrameBudgetMs = 8;

        /// <summary>Čekající dotaz; Cancelled = volající už to vzdal.</summary>
        private sealed class Job
        {
            public Func<object> Query;
            public TaskCompletionSource<object> Result;
            public bool Cancelled;
        }

        private readonly Queue<Job> jobs = new Queue<Job>();

        /// <summary>Zařadí dotaz a počká na výsledek. Volat jen mimo hlavní vlákno.</summary>
        /// <param name="query">Dotaz, který proběhne na hlavním vlákně.</param>
        /// <param name="timeout">Jak dlouho čekat (hra při načítání neodpovídá).</param>
        public object Run(Func<object> query, TimeSpan timeout)
        {
            var job = new Job { Query = query, Result = new TaskCompletionSource<object>() };
            lock (jobs)
                jobs.Enqueue(job);

            if (Task.WaitAny(new Task[] { job.Result.Task }, timeout) < 0)
            {
                lock (jobs)
                    job.Cancelled = true;
                throw new BridgeException("Hra neodpověděla včas (nejspíš se načítá nebo ukládá).");
            }
            return job.Result.Task.GetAwaiter().GetResult();
        }

        /// <summary>Vyřídí čekající dotazy. Volá se každý snímek z hlavního vlákna.</summary>
        public void Pump()
        {
            var watch = Stopwatch.StartNew();
            do
            {
                Job job;
                lock (jobs)
                {
                    if (jobs.Count == 0)
                        return;
                    job = jobs.Dequeue();
                    if (job.Cancelled)
                        continue;
                }
                try
                {
                    job.Result.SetResult(job.Query());
                }
                catch (Exception e)
                {
                    job.Result.SetException(e);
                }
            }
            while (watch.ElapsedMilliseconds < FrameBudgetMs);
        }
    }
}
