using System.Diagnostics;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Thread « Rollback shadow » (contrat-rollback.md, section 4) : rejoue la copie fantôme à partir d'un pas de départ, un pas à la fois, tant que le pas existe
/// dans l'historique (<c>s ≤ RecordedStep</c>), et publie <c>CompletedStep</c> après chacun. Le thread de simulation publie une demande (génération, départ) et lit
/// l'avancement ; il n'attend jamais, ne prend aucun verrou. La demande et l'avancement portent la génération : un pas d'une demande périmée n'est jamais pris
/// pour celui de la demande courante. Départ 0 = au repos ; <see cref="IsParked"/> dit que le thread a vu la demande de repos et n'utilise plus la copie.
/// Réveil comme les travailleurs de <c>CarWorld</c> : attente active bornée, puis sommeil sur un événement.
/// </summary>
internal sealed class RollbackWorker : IDisposable
{
    private const int StepBits = 40;
    private const long StepMask = (1L << StepBits) - 1;
    private static readonly long ActiveSpinTicks = Stopwatch.Frequency * 2 / 1000;
    private static readonly long IdleSpinTicks = Stopwatch.Frequency * 50 / 1_000_000;

    private readonly ShadowRun _run;
    private readonly PlayerHistory _history;
    private readonly ManualResetEventSlim _wake = new(false);
    private readonly Thread _thread;
    private volatile bool _stop;
    private int _sleeping, _started;
    private long _request, _progress, _stepping, _parked, _faulted;
    private long _generation;

    public RollbackWorker(ShadowRun run, PlayerHistory history)
    {
        _run = run;
        _history = history;
        // Le premier Wait bloquant alloue l'objet de verrou de l'événement : maintenant, pas au premier sommeil du thread.
        _wake.Wait(1);
        _thread = new Thread(Loop) { IsBackground = true, Name = "Rollback shadow", Priority = Thread.CurrentThread.Priority };
        _thread.Start();
        // Un thread alloue en démarrant : on l'attend, pour que rien ne démarre tard, dans un pas.
        SpinWait spin = default;
        while (Volatile.Read(ref _started) == 0) spin.SpinOnce(sleep1Threshold: -1);
    }

    /// <summary>Un travail est en cours (thread de simulation seulement).</summary>
    public bool Active { get; private set; }

    public bool IsAlive => _thread.IsAlive;

    /// <summary>Le thread a vu la dernière demande de repos : la copie fantôme est libre pour le thread de simulation.</summary>
    public bool IsParked => !Active && Volatile.Read(ref _parked) == _generation;

    /// <summary>Le travail de la génération courante a échoué (exception de la copie).</summary>
    public bool Faulted => Volatile.Read(ref _faulted) == _generation;

    /// <summary>Lance (ou relance) un travail depuis <paramref name="start"/> ; la copie charge l'état de son entrée.</summary>
    public void Start(long start)
    {
        Active = true;
        Publish(start);
    }

    /// <summary>Arrête le travail en cours : le thread passe au repos à son prochain tour.</summary>
    public void Cancel()
    {
        Active = false;
        Publish(0);
    }

    private void Publish(long start)
    {
        _generation++;
        Volatile.Write(ref _request, (_generation << StepBits) | start);
        _wake.Set();
    }

    /// <summary>Vrai si la copie a fait le pas <paramref name="step"/> (ou l'a commencé) dans la génération courante : une correction pour ce pas arriverait trop tard.</summary>
    public bool HasReached(long step)
    {
        long stepping = Interlocked.CompareExchange(ref _stepping, 0, 0);
        return (stepping >> StepBits) == _generation && (stepping & StepMask) >= step;
    }

    /// <summary>La copie a rejoué jusqu'au pas <c>step − 1</c> : son état est celui du début de <paramref name="step"/>.</summary>
    public bool HasCaughtUp(long step) => Volatile.Read(ref _progress) == ((_generation << StepBits) | (step - 1));

    /// <summary>Après l'enregistrement d'un pas : réveille le thread s'il dort en attendant ce pas.</summary>
    public void Nudge()
    {
        Thread.MemoryBarrier();
        if (Volatile.Read(ref _sleeping) != 0) _wake.Set();
    }

    /// <summary>Attend (au plus <paramref name="limit"/>) que le thread ait vu la demande de repos : à la remise à zéro, jamais dans un pas.</summary>
    public bool WaitParked(TimeSpan limit)
    {
        long deadline = Stopwatch.GetTimestamp() + (long)(limit.TotalSeconds * Stopwatch.Frequency);
        SpinWait spin = default;
        while (!IsParked)
        {
            if (Stopwatch.GetTimestamp() > deadline) return false;
            spin.SpinOnce(sleep1Threshold: -1);
        }
        return true;
    }

    public void Dispose()
    {
        _stop = true;
        _wake.Set();
        _thread.Join(TimeSpan.FromSeconds(1));
    }

    // ---- thread de travail -----------------------------------------------------------------------------------------

    private void Loop()
    {
        _run.Bind();
        Volatile.Write(ref _started, 1);
        long mine = 0, generation = 0, next = 0;
        bool active = false;
        long idleSince = Stopwatch.GetTimestamp();
        while (!_stop)
        {
            long request = Volatile.Read(ref _request);
            if (request != mine)
            {
                mine = request;
                generation = request >> StepBits;
                long start = request & StepMask;
                if (start == 0)
                {
                    active = false;
                    Volatile.Write(ref _parked, generation);
                    continue;
                }
                active = true;
                next = start;
                _run.Begin(start);
                Volatile.Write(ref _progress, (generation << StepBits) | (start - 1));
                idleSince = Stopwatch.GetTimestamp();
                continue;
            }
            if (active && next <= _history.RecordedStep)
            {
                // Lue après RecordedStep : une demande de repos publiée avant l'enregistrement du pas est vue ici.
                if (Volatile.Read(ref _request) != mine) continue;
                Interlocked.Exchange(ref _stepping, (generation << StepBits) | next);
                try { _run.Step(next); }
                catch (Exception)
                {
                    Volatile.Write(ref _faulted, generation);
                    active = false;
                    continue;
                }
                Volatile.Write(ref _progress, (generation << StepBits) | next);
                next++;
                idleSince = Stopwatch.GetTimestamp();
                continue;
            }
            if (Stopwatch.GetTimestamp() - idleSince < (active ? ActiveSpinTicks : IdleSpinTicks)) { Thread.SpinWait(8); continue; }
            Volatile.Write(ref _sleeping, 1);
            _wake.Reset();
            Thread.MemoryBarrier();
            if (!_stop && Volatile.Read(ref _request) == mine && !(active && next <= _history.RecordedStep)) _wake.Wait();
            Volatile.Write(ref _sleeping, 0);
            idleSince = Stopwatch.GetTimestamp();
        }
    }
}
