using RacingGame.Physics;
using System.Diagnostics;
using RacingGame.Host;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Horloge virtuelle des contrôles : le temps n'avance que lorsque le contrôle le décide, jamais avec l'horloge murale. Une boucle
/// temps réel qui attend une échéance (<see cref="IDeadlineWaiter"/>) est servie dès que le temps l'atteint : elle calcule aussi
/// vite que la machine le permet et rend le même résultat quelle que soit la charge. Même fréquence que Stopwatch, pour que les
/// conversions du code de production (Stopwatch.Frequency) restent exactes.
/// <para>Deux usages : <see cref="Free"/> (le temps saute à chaque échéance, la boucle tourne sans frein et le contrôle attend un
/// état de la boucle) ou pas à pas (<see cref="RunUntil"/> : les échéances jusqu'à une date, puis retour quand la boucle attend la suivante).</para>
/// </summary>
public sealed class VirtualClock : TimeProvider, IDeadlineWaiter
{
    private readonly object _gate = new();
    private long _now;
    private long _limit;
    private long _generation;
    private int _blocked;

    /// <param name="free">Vrai : aucune limite, chaque échéance est servie aussitôt.</param>
    public VirtualClock(bool free = false)
    {
        _now = Origin;
        _limit = free ? long.MaxValue : Origin;
    }

    /// <summary>Origine arbitraire non nulle (un horodatage nul vaut « aucun » pour certains consommateurs).</summary>
    public const long Origin = 1_000_000_000L;

    public override long TimestampFrequency => Stopwatch.Frequency;

    /// <summary>Heure locale = UTC : un nom de fichier daté ne dépend pas du fuseau de la machine.</summary>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long GetTimestamp() => Volatile.Read(ref _now);

    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        .AddSeconds((GetTimestamp() - Origin) / (double)TimestampFrequency);

    public long Ticks(double seconds) => (long)Math.Round(seconds * TimestampFrequency);

    public double Seconds(long ticks) => ticks / (double)TimestampFrequency;

    /// <summary>Temps écoulé depuis l'origine, en secondes.</summary>
    public double ElapsedSeconds => Seconds(GetTimestamp() - Origin);

    public void WaitUntil(long deadline)
    {
        lock (_gate)
        {
            while (deadline > _limit)
            {
                long generation = _generation;
                _blocked++;
                Monitor.PulseAll(_gate);
                while (generation == _generation)
                    if (!Monitor.Wait(_gate, HeadlessEnvironment.Guard))
                        throw new TimeoutException("horloge virtuelle : aucune avance du temps pendant le délai de garde");
            }
            if (deadline > _now) Volatile.Write(ref _now, deadline);
        }
    }

    /// <summary>Temps consommé par le fil appelant (calcul simulé, blocage) : l'horloge avance sans attendre de limite.</summary>
    public void Consume(long ticks)
    {
        lock (_gate) Volatile.Write(ref _now, _now + ticks);
    }

    /// <summary>
    /// Sert toutes les échéances jusqu'à <paramref name="target"/>, puis rend la main quand <paramref name="waiters"/> fils
    /// attendent une échéance plus lointaine (état stable : la boucle a fait exactement les lots dus). Le temps vaut alors
    /// <paramref name="target"/>. Zéro fil attendu : la limite est posée sans attendre (boucle en pause).
    /// </summary>
    public void RunUntil(long target, int waiters = 1)
    {
        lock (_gate)
        {
            _limit = target;
            _generation++;
            _blocked = 0;
            Monitor.PulseAll(_gate);
            while (_blocked < waiters)
                if (!Monitor.Wait(_gate, HeadlessEnvironment.Guard))
                    throw new TimeoutException($"horloge virtuelle : {_blocked} fil(s) en attente sur {waiters} attendu(s) pendant le délai de garde");
            if (_now < target) Volatile.Write(ref _now, target);
        }
    }

    /// <summary>Avance de <paramref name="seconds"/> depuis le temps courant (voir <see cref="RunUntil"/>).</summary>
    public void Run(double seconds, int waiters = 1) => RunUntil(GetTimestamp() + Ticks(seconds), waiters);

    /// <summary>Lève toute limite : les attentes en cours et à venir sont servies aussitôt (avant l'arrêt d'une boucle).</summary>
    public void Release()
    {
        lock (_gate)
        {
            _limit = long.MaxValue;
            _generation++;
            Monitor.PulseAll(_gate);
        }
    }
}

/// <summary>
/// Hôte cadencé pas à pas : la boucle de simulation ne calcule que lorsque le contrôle fait avancer le temps virtuel, une image
/// cliente = <see cref="GameHost.Tick"/> puis <see cref="Advance"/>. Se passe à <see cref="HostOptions.LoopOptions"/> ; démarrer par
/// <see cref="Start"/> et libérer le résultat avant l'hôte (déclaré après lui), sans quoi la boucle ne s'arrête pas.
/// </summary>
public sealed class SteppedHost : IDisposable
{
    private GameHost? _host;

    public VirtualClock Clock { get; } = new();

    public RealtimeLoopOptions LoopOptions => new(HighPriority: false, Clock: Clock);

    /// <summary>Démarre l'hôte et attend que la boucle ait fait son premier lot.</summary>
    public SteppedHost Start(GameHost host)
    {
        host.Start();
        Attach(host);
        return this;
    }

    /// <summary>Suit un hôte que l'appelant vient de démarrer lui-même (API native) et attend son premier lot.</summary>
    public void Attach(GameHost host)
    {
        _host = host;
        Advance(0d);
    }

    /// <summary>Une image du client : <see cref="GameHost.Tick"/> puis la simulation due pendant <paramref name="seconds"/>.</summary>
    public void Image(double seconds, ref FrameView view)
    {
        _host!.Tick(seconds, ref view);
        Advance(seconds);
    }

    /// <summary>Fait avancer le temps : la boucle a ensuite fait exactement les lots dus, ou attend la reprise si elle est en pause.</summary>
    public void Advance(double seconds)
    {
        RealtimePhysicsLoop loop = _host!.Loop!;
        if (!loop.IsPaused)
        {
            Clock.Run(seconds);
            return;
        }
        Clock.Run(seconds, waiters: 0);
        HeadlessEnvironment.Until(() => loop.IsParked || loop.HasFailed, "la boucle en pause doit attendre la reprise");
    }

    public void Dispose() => Clock.Release();
}

/// <summary>
/// Horloge qui avance d'un pas fixe à chaque lecture : un budget en durée s'épuise après un nombre de lectures connu, donc au
/// même endroit du calcul sur toutes les machines. La première lecture rend l'origine.
/// </summary>
public sealed class SteppingClock(double secondsPerRead) : TimeProvider
{
    private readonly long _step = (long)Math.Round(secondsPerRead * Stopwatch.Frequency);
    private long _now = VirtualClock.Origin;

    public override long TimestampFrequency => Stopwatch.Frequency;

    public override long GetTimestamp() => Interlocked.Add(ref _now, _step) - _step;
}
