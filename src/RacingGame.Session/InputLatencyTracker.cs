using System.Diagnostics;

namespace RacingGame.Session;

/// <summary>Étapes mesurées du chemin logiciel du volant.</summary>
public enum LatencyStage
{
    /// <summary>Lecture du périphérique jusqu'à la fin du pas physique qui la consomme.</summary>
    WheelToPhysics = 0,
    /// <summary>Lecture du périphérique jusqu'à l'envoi du couple calculé à partir de ce pas (publication et traitement FFB compris).</summary>
    WheelToTorque = 1,
    /// <summary>Lecture du périphérique jusqu'à la construction de l'image qui affiche ce pas (sortie de <c>GameHost.Tick</c>).</summary>
    WheelToImage = 2,
}

/// <summary>Moyenne, 99e centile et maximum d'une étape, en millisecondes, sur une fenêtre ; <paramref name="Samples"/> = 0 : aucune mesure.</summary>
public readonly record struct LatencyStats(float AverageMs, float P99Ms, float MaxMs, long Samples);

/// <summary>
/// Latence logicielle du volant, relevée sans allocation : chaque pas publié inscrit dans un anneau l'instant de la lecture du périphérique
/// (<c>FastAxes.Timestamp</c>, ou la capture de l'image sans axe rapide) ; le fil du retour de force et le fil principal retrouvent cet
/// instant par le numéro du pas qu'ils traitent. Un seul écrivain par étape. L'écran (balayage, temps de réponse de la dalle) et l'actionneur
/// (moteur du volant, jeu mécanique) ne sont PAS compris : la mesure s'arrête à l'envoi du couple et à la fin de la construction de l'image.
/// </summary>
public sealed class InputLatencyTracker
{
    private const int RingSize = 256;
    private const long AttemptStride = 1_000_000_000L;

    private readonly long[] _keys = new long[RingSize];
    private readonly long[] _stamps = new long[RingSize];
    private readonly LatencyStat[] _stats = [new(), new(), new()];
    private long _frequency = Stopwatch.Frequency;

    /// <summary>Ticks par seconde de l'horloge des horodatages (celle de la boucle ; Stopwatch en jeu).</summary>
    public long Frequency
    {
        get => Volatile.Read(ref _frequency);
        set => Volatile.Write(ref _frequency, value > 0 ? value : Stopwatch.Frequency);
    }

    private static long Key(long attempt, long tick) => attempt * AttemptStride + tick;

    /// <summary>
    /// Fil de simulation, à la fin d'un pas publié : <paramref name="inputTimestamp"/> est l'instant de lecture du périphérique (0 : inconnu),
    /// <paramref name="completed"/> l'instant courant.
    /// </summary>
    public void NoteStep(long attempt, long tick, long inputTimestamp, long completed)
    {
        int slot = (int)((attempt * 31 + tick) & (RingSize - 1));
        Volatile.Write(ref _keys[slot], -1);
        Volatile.Write(ref _stamps[slot], inputTimestamp);
        Volatile.Write(ref _keys[slot], Key(attempt, tick));
        if (inputTimestamp > 0) _stats[(int)LatencyStage.WheelToPhysics].Record(completed - inputTimestamp, completed, Frequency);
    }

    /// <summary>Fil du retour de force, juste après l'envoi du couple du pas <paramref name="tick"/>.</summary>
    public void RecordTorqueSent(long attempt, long tick, long now) => RecordFrom(LatencyStage.WheelToTorque, attempt, tick, now);

    /// <summary>Fil principal, à la fin de la construction de l'image qui affiche le dernier pas publié.</summary>
    public void RecordImageBuilt(long attempt, long tick, long now) => RecordFrom(LatencyStage.WheelToImage, attempt, tick, now);

    private void RecordFrom(LatencyStage stage, long attempt, long tick, long now)
    {
        long key = Key(attempt, tick);
        int slot = (int)((attempt * 31 + tick) & (RingSize - 1));
        if (Volatile.Read(ref _keys[slot]) != key) return;
        long stamp = Volatile.Read(ref _stamps[slot]);
        if (stamp <= 0 || Volatile.Read(ref _keys[slot]) != key) return;
        _stats[(int)stage].Record(now - stamp, now, Frequency);
    }

    /// <summary>Dernière fenêtre complète d'une seconde, sinon la fenêtre en cours.</summary>
    public LatencyStats Read(LatencyStage stage) => _stats[(int)stage].Window(Frequency);

    /// <summary>Toute la session depuis la création.</summary>
    public LatencyStats ReadSession(LatencyStage stage) => _stats[(int)stage].Total(Frequency);
}

internal sealed class LatencyStat
{
    private const int ClassCount = 251; // classes de 0,1 ms jusqu'à 25 ms, la dernière absorbe le reste

    private readonly object _gate = new();
    private readonly long[] _classes = new long[ClassCount];
    private readonly long[] _totalClasses = new long[ClassCount];
    private long _sum, _count, _max, _windowStart, _totalSum, _totalCount, _totalMax;
    private LatencyStats _last;
    private bool _hasLast;

    public void Record(long ticks, long now, long frequency)
    {
        if (ticks < 0) ticks = 0;
        int index = (int)Math.Min(ClassCount - 1, ticks * 10_000 / frequency);
        lock (_gate)
        {
            if (_count == 0 && !_hasLast) _windowStart = now;
            _sum += ticks;
            _count++;
            if (ticks > _max) _max = ticks;
            _classes[index]++;
            _totalSum += ticks;
            _totalCount++;
            if (ticks > _totalMax) _totalMax = ticks;
            _totalClasses[index]++;
            if (now - _windowStart >= frequency)
            {
                _last = Compute(_sum, _count, _max, _classes, frequency);
                _hasLast = true;
                _windowStart = now;
                _sum = _count = _max = 0;
                Array.Clear(_classes);
            }
        }
    }

    public LatencyStats Window(long frequency)
    {
        lock (_gate) return _hasLast ? _last : Compute(_sum, _count, _max, _classes, frequency);
    }

    public LatencyStats Total(long frequency)
    {
        lock (_gate) return Compute(_totalSum, _totalCount, _totalMax, _totalClasses, frequency);
    }

    private static LatencyStats Compute(long sum, long count, long max, long[] classes, long frequency)
    {
        if (count == 0) return default;
        long threshold = (count * 99 + 99) / 100, cumulative = 0;
        float p99 = max * 1000f / frequency;
        for (int i = 0; i < ClassCount - 1; i++)
        {
            cumulative += classes[i];
            if (cumulative >= threshold) { p99 = Math.Min(p99, (i + 1) / 10f); break; }
        }
        return new LatencyStats((float)(sum * 1000d / frequency / count), p99, max * 1000f / frequency, count);
    }
}
