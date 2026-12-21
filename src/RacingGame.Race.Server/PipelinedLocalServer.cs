using System.Diagnostics;
using System.Runtime.ExceptionServices;
using RacingGame.Session;

namespace RacingGame.Race.Server;

/// <summary>
/// Mode en pipeline du monde des IA (contrat-pipeline.md, section 3) : le serveur local tourne dans un thread « AI pipeline », un lot derrière le joueur.
/// <see cref="AdvanceStep"/>, appelé par la session après le pas N du joueur, attend la fin du travail N − 1 puis publie le travail N et rend la main :
/// le monde des IA calcule N pendant que le joueur calcule N + 1. Avec 2 lots de latence, la session au pas N + 2 lit des messages émis au plus tard au pas N,
/// déjà publiés. Le transport est <see cref="RacingGame.Race.Protocol.InMemoryRaceLink"/> à un producteur et un consommateur par sens ; ni verrou ni allocation dans le pas.
/// <see cref="Reset"/>, <see cref="Republish"/> et <see cref="Dispose"/> attendent la fin du travail en cours puis s'exécutent dans le thread appelant.
/// </summary>
public sealed class PipelinedLocalServer : SeparateLocalServer
{
    // Jobs published by the session thread (_requested, after _pendingStep) and finished by the pipeline thread (_completed): one job at a time.
    private long _requested, _completed, _pendingStep;
    private ExceptionDispatchInfo? _fault;
    private Thread? _thread;
    private ManualResetEventSlim? _wake;
    private volatile bool _stop;
    private long _threadAllocatedBytes;

    private static readonly long SpinTicks = Stopwatch.Frequency * 50 / 1_000_000;

    public PipelinedLocalServer(RaceServer inner) : base(inner) { }

    /// <summary>Octets alloués par le thread du pipeline depuis sa création, relevés à la fin de chaque travail (banc et contrôles).</summary>
    public long ThreadAllocatedBytes => Volatile.Read(ref _threadAllocatedBytes);

    /// <summary>Pas du dernier travail fini.</summary>
    public long CompletedJobs => Volatile.Read(ref _completed);

    // The thread is created at the first Reset, on the simulation thread whose priority it takes; the first blocking wait of the event allocates its lock: take it now.
    private void EnsureThread()
    {
        if (_thread is not null || _stop) return;
        _wake = new ManualResetEventSlim(false);
        _wake.Wait(1);
        _thread = new Thread(Loop) { IsBackground = true, Name = "AI pipeline", Priority = Thread.CurrentThread.Priority };
        _thread.Start();
    }

    public override void AdvanceStep(long step)
    {
        if (_thread is null) EnsureThread();
        WaitIdle();
        _pendingStep = step;
        Volatile.Write(ref _requested, _requested + 1);
        _wake!.Set();
    }

    /// <summary>Attend la fin du travail publié (attente active, puis cède le processeur) ; relance dans ce thread l'exception qu'il a levée.</summary>
    public override void WaitIdle()
    {
        if (Volatile.Read(ref _completed) != _requested)
        {
            SpinWait spin = default;
            while (Volatile.Read(ref _completed) != _requested) spin.SpinOnce(sleep1Threshold: -1);
        }
        if (_fault is { } fault)
        {
            _fault = null;
            fault.Throw();
        }
    }

    public override void Reset(long attempt)
    {
        EnsureThread();
        WaitIdle();
        base.Reset(attempt);
    }

    public override void Republish()
    {
        WaitIdle();
        base.Republish();
    }

    public override void Dispose()
    {
        _stop = true;
        try { WaitIdle(); }
        catch (Exception) { }
        _wake?.Set();
        _thread?.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        base.Dispose();
    }

    private void Loop()
    {
        long done = 0;
        long idleSince = Stopwatch.GetTimestamp();
        ManualResetEventSlim wake = _wake!;
        while (!_stop)
        {
            if (Volatile.Read(ref _requested) == done)
            {
                if (Stopwatch.GetTimestamp() - idleSince < SpinTicks) { Thread.SpinWait(8); continue; }
                wake.Reset();
                Interlocked.MemoryBarrier();
                if (Volatile.Read(ref _requested) == done && !_stop) wake.Wait();
                idleSince = Stopwatch.GetTimestamp();
                continue;
            }
            Run(_pendingStep);
            done++;
            Volatile.Write(ref _threadAllocatedBytes, GC.GetAllocatedBytesForCurrentThread());
            Volatile.Write(ref _completed, done);
            idleSince = Stopwatch.GetTimestamp();
        }
    }

    private void Run(long step)
    {
        if (_fault is not null) return;
        try { base.AdvanceStep(step); }
        catch (Exception exception) { _fault = ExceptionDispatchInfo.Capture(exception); }
    }
}
