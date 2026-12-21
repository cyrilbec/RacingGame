namespace RacingGame.Race.Protocol;

/// <summary>
/// Synchronisation de l'horloge d'un client sur le serveur (contrat-transport.md, section 5) : estimation de l'écart de pas par
/// la moyenne des quatre échantillons d'aller-retour les plus courts, synchronisation initiale après vingt réponses, puis régulateur PI de la cadence.
/// Aucun accès au temps mural : tout vient des pas locaux. Aucune allocation.
/// </summary>
public sealed class ClockSync
{
    public const int RingSize = 32;
    public const int InitialSamples = 20;
    public const int BestCount = 4;
    public const double MaxRate = 0.005;
    public const double Kp = 0.0001;
    public const double Ki = Kp / 20;

    /// <summary>Pong consécutifs à plus de <see cref="ResyncSteps"/> de <see cref="StepOffset"/> qui recalent l'horloge (0,5 s à un Ping tous les <c>Hz/10</c> pas).</summary>
    public const int ResyncPongs = 5;

    private readonly long[] _rtt = new long[RingSize];
    private readonly double[] _offset = new double[RingSize];
    private readonly int[] _best = new int[BestCount];
    private int _count, _next;
    private long _pongs;
    private long _lastLocalStep;
    private double _integral;
    private int _far;
    private readonly long[] _farRtt = new long[ResyncPongs];
    private readonly double[] _farOffset = new double[ResyncPongs];

    public ClockSync(int hz)
    {
        if (hz < 4) throw new ArgumentOutOfRangeException(nameof(hz));
        Hz = hz;
        PingIntervalSteps = Math.Max(1, hz / 10);
        ResyncSteps = Math.Max(1, hz / 10);
    }

    public int Hz { get; }

    /// <summary>Un Ping tous les <c>Hz/10</c> pas locaux (au moins 1).</summary>
    public int PingIntervalSteps { get; }

    /// <summary>Écart (pas ; 100 ms, la tolérance haute de la vraisemblance du serveur : au-delà, les états du client sont déjà refusés) de <see cref="ResyncPongs"/> Pong consécutifs à <see cref="StepOffset"/> qui déclenche un recalage.</summary>
    public int ResyncSteps { get; }

    /// <summary>Recalages de l'horloge après la synchronisation initiale (saut de l'horloge locale ou du serveur : saccade, chargement, veille).</summary>
    public int Resyncs { get; private set; }

    /// <summary>Pas ajouté au pas local pour obtenir le pas du serveur ; fixé une fois par la synchronisation initiale.</summary>
    public long StepOffset { get; private set; }

    public bool Synchronized { get; private set; }

    /// <summary>Estimation de l'écart (pas) : celui de la moyenne des offsets des 4 plus petits aller-retour de l'anneau.</summary>
    public double Estimate { get; private set; }

    /// <summary>Aller-retour (pas) de l'échantillon retenu.</summary>
    public long BestRtt { get; private set; }

    /// <summary>Correction de cadence dans [−0,005 ; +0,005] ; positive : le client accélère. 0 avant la synchronisation.</summary>
    public double Rate { get; private set; }

    public long Pongs => _pongs;

    /// <summary>Repart de zéro : la session du client recommence ses pas locaux (nouvelle connexion), l'écart est à refaire.</summary>
    public void Reset()
    {
        _count = _next = 0;
        _pongs = 0;
        _lastLocalStep = 0;
        _integral = 0;
        _far = 0;
        Resyncs = 0;
        StepOffset = 0;
        Synchronized = false;
        Estimate = 0;
        BestRtt = 0;
        Rate = 0;
    }

    /// <summary>Un Pong de <paramref name="clientStep"/> et <paramref name="serverStep"/> reçu au pas local <paramref name="localStep"/>.</summary>
    public void OnPong(long clientStep, long serverStep, long localStep)
    {
        long rtt = localStep - clientStep;
        double offset = serverStep + rtt / 2d - localStep;
        _rtt[_next] = rtt;
        _offset[_next] = offset;
        _next = (_next + 1) % RingSize;
        if (_count < RingSize) _count++;
        _pongs++;

        Estimate = Average(out long bestRtt, out long worstRtt);
        BestRtt = bestRtt;

        if (!Synchronized)
        {
            // Des Pong de plus d'une seconde d'aller-retour (le chemin de retour attendait derrière un gros envoi) ne fixent pas l'écart :
            // la moyenne ne se fie qu'à des échantillons dont les quatre meilleurs sont courts.
            if (_pongs < InitialSamples || worstRtt > Hz)
            {
                _lastLocalStep = localStep;
                return;
            }
            StepOffset = (long)Math.Round(Estimate, MidpointRounding.AwayFromZero);
            Synchronized = true;
            _far = 0;
        }
        else if (Math.Abs(offset - StepOffset) > ResyncSteps)
        {
            _farRtt[_far] = rtt;
            _farOffset[_far] = offset;
            if (++_far >= ResyncPongs) Resync();
        }
        else _far = 0;

        double dt = Math.Max(0, localStep - _lastLocalStep) / (double)Hz;
        _lastLocalStep = localStep;
        double e = Estimate - StepOffset;
        double limit = MaxRate / Ki;
        _integral = Math.Clamp(_integral + e * dt, -limit, limit);
        Rate = Math.Clamp(Kp * e + Ki * _integral, -MaxRate, MaxRate);
    }

    // L'horloge a sauté : l'anneau ne garde que les derniers échantillons, l'écart en est la nouvelle estimation, le régulateur repart de zéro.
    private void Resync()
    {
        for (int i = 0; i < ResyncPongs; i++)
        {
            _rtt[i] = _farRtt[i];
            _offset[i] = _farOffset[i];
        }
        _count = ResyncPongs;
        _next = ResyncPongs % RingSize;
        _far = 0;
        Estimate = Average(out long bestRtt, out _);
        BestRtt = bestRtt;
        StepOffset = (long)Math.Round(Estimate, MidpointRounding.AwayFromZero);
        _integral = 0;
        Resyncs++;
    }

    // Moyenne des écarts des quatre plus petits aller-retour, du plus récent au plus ancien : à égalité, le plus récent reste devant.
    private double Average(out long bestRtt, out long worstRtt)
    {
        int found = 0;
        for (int i = 0; i < _count; i++)
        {
            int slot = (_next - 1 - i + 2 * RingSize) % RingSize;
            int pos = found;
            while (pos > 0 && _rtt[slot] < _rtt[_best[pos - 1]]) pos--;
            if (pos >= BestCount) continue;
            int last = Math.Min(found, BestCount - 1);
            for (int k = last; k > pos; k--) _best[k] = _best[k - 1];
            _best[pos] = slot;
            if (found < BestCount) found++;
        }
        double sum = 0;
        for (int i = 0; i < found; i++) sum += _offset[_best[i]];
        bestRtt = _rtt[_best[0]];
        worstRtt = _rtt[_best[found - 1]];
        return sum / found;
    }

    /// <summary>Le Pong qui répond à <paramref name="ping"/> au pas <paramref name="serverStep"/> du serveur.</summary>
    public static ClockMessage Reply(in ClockMessage ping, long serverStep) =>
        new(new MessageHeader(ParticipantId.Server, ping.Header.From, serverStep, 0, 0), ClockKind.Pong, ping.ClientStep, serverStep);
}
