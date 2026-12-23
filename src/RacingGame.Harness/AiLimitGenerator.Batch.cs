using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace RacingGame.Harness;

public static partial class AiLimitGenerator
{
    /// <summary>
    /// Traite les couples, <paramref name="pairs"/> de front. Un couple en échec ou en erreur n'arrête pas les suivants. <paramref name="deliver"/> reçoit chaque
    /// résultat dans l'ordre des couples, un à la fois et toujours depuis le fil appelant : jamais en parallèle. Les couples sont lus un par un, depuis le fil
    /// appelant (le chargement paresseux n'est pas sûr entre fils) et au plus <c>2 × pairs</c> à la fois en mémoire. Tous les couples en cours se partagent
    /// <paramref name="threads"/> fils (0 : <see cref="AiLimitOptions.Threads"/> du premier couple), par un seul ordonnanceur ; le résultat d'un couple ne dépend
    /// ni de ce budget ni du nombre de couples de front. <paramref name="log"/> peut être appelé depuis plusieurs fils ; il est alors sérialisé.
    /// Annulation ou exception imprévue : les couples en cours sont arrêtés, ceux déjà finis sont livrés dans l'ordre, puis l'exception remonte.
    /// </summary>
    public static IReadOnlyList<AiLimitResult> RunAll(IEnumerable<AiLimitJob> jobs, IAiLimitStore store, Action<AiLimitJob, AiLimitResult> deliver, Action<string>? log = null, CancellationToken cancel = default, int pairs = 1, int threads = 0)
    {
        pairs = Math.Max(1, pairs);
        object gate = new();
        Action<string>? safeLog = log is null || pairs == 1 ? log : line => { lock (gate) log(line); };
        List<AiLimitResult> results = [];
        Queue<(AiLimitJob Job, Task<AiLimitResult> Task)> pending = new();
        using CancellationTokenSource abort = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        TaskScheduler? scheduler = null;

        void Deliver((AiLimitJob Job, Task<AiLimitResult> Task) head)
        {
            AiLimitResult result = head.Task.GetAwaiter().GetResult();
            results.Add(result);
            deliver(head.Job, result);
        }

        void DeliverCompleted()
        {
            while (pending.Count > 0 && pending.Peek().Task.IsCompleted) Deliver(pending.Dequeue());
        }

        try
        {
            foreach (AiLimitJob job in jobs)
            {
                cancel.ThrowIfCancellationRequested();
                scheduler ??= new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, Math.Max(1, threads > 0 ? threads : job.Options.Threads)).ConcurrentScheduler;
                // Une place libre : moins de couples en calcul que de fronts, et pas plus de 2 × fronts jamais livrés (un couple lent en tête retient les suivants).
                while (true)
                {
                    DeliverCompleted();
                    Task[] running = [.. pending.Select(p => p.Task).Where(t => !t.IsCompleted)];
                    if (running.Length < pairs && pending.Count < 2 * pairs) break;
                    Task.WaitAny(running);
                }
                TaskScheduler shared = scheduler;
                AiLimitJob current = job;
                pending.Enqueue((job, Task.Factory.StartNew(() => RunTimed(current, store, safeLog, abort.Token, shared), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
            }
            while (pending.Count > 0) Deliver(pending.Dequeue());
        }
        catch
        {
            abort.Cancel();
            try { Task.WaitAll(pending.Select(p => (Task)p.Task).ToArray()); } catch (AggregateException) { }
            while (pending.Count > 0)
            {
                (AiLimitJob Job, Task<AiLimitResult> Task) head = pending.Dequeue();
                if (head.Task.IsCompletedSuccessfully) Deliver(head);
            }
            throw;
        }
        return results;
    }

    private static AiLimitResult RunTimed(AiLimitJob job, IAiLimitStore store, Action<string>? log, CancellationToken cancel, TaskScheduler scheduler)
    {
        PairTimer timer = PairTimer.Start();
        AiLimitResult result;
        try { result = Run(job, store, log, cancel, scheduler); }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or InvalidDataException or IOException)
        {
            result = new AiLimitResult(AiLimitOutcome.Error, null, exception.Message);
            log?.Invoke($"{job.StageId} {job.VehicleId} : erreur ({exception.Message})");
        }
        return result with { Elapsed = timer.Elapsed };
    }

    /// <summary>Parallel.For sur l'ordonnanceur commun : l'exception d'un corps remonte telle quelle, une annulation seulement s'il n'y en a pas d'autre.</summary>
    private static void ForAll(int count, int threads, TaskScheduler? scheduler, Action<int> body)
    {
        try
        {
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(threads, count)), TaskScheduler = scheduler ?? TaskScheduler.Default }, body);
        }
        catch (AggregateException aggregate)
        {
            Exception[] inner = [.. aggregate.Flatten().InnerExceptions];
            ExceptionDispatchInfo.Throw(inner.FirstOrDefault(e => e is not OperationCanceledException) ?? inner[0]);
        }
    }
}

/// <summary>Durée propre d'un couple, affichée par l'outil : jamais jugée ni écrite dans un fichier (déclaré dans <c>determinisme-adaptateurs.txt</c>).</summary>
internal sealed class PairTimer
{
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    public static PairTimer Start() => new();
    public TimeSpan Elapsed => _watch.Elapsed;
}
