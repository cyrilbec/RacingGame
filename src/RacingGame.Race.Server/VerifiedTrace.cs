using RacingGame.Physics.Contracts;

namespace RacingGame.Race.Server;

/// <summary>Un état reçu d'un humain et gardé pour la vérification : le pas de son émission (en pas du serveur) et l'état tel qu'il est arrivé.</summary>
public readonly record struct TraceEntry(long Step, VehicleState State);

/// <summary>
/// États reçus d'un humain pendant la course, gardés pour comparer au replay (contrat-verification.md, section 2) : l'état des pas de passage de ligne et,
/// entre deux, un état toutes les 0,1 s. Préalloué à la composition de l'humain ; l'ajout ne coûte aucune allocation. Un tour finit à son passage de ligne.
/// </summary>
public sealed class VerifiedTrace
{
    /// <summary>Un état au moins toutes les 0,1 s, soit 10 Hz.</summary>
    public const int RateHz = 10;

    /// <summary>Capacité par tour : dix minutes à 10 Hz.</summary>
    public const int EntriesPerLap = 600 * RateHz;

    /// <summary>Capacité maximale : une heure de course à 10 Hz.</summary>
    public const int MaxEntries = 3600 * RateHz;

    private readonly TraceEntry[] _entries;
    private readonly int[] _lapEnds;
    private int _count, _laps;
    private long _lastStep = long.MinValue;

    public VerifiedTrace(int laps, int hz)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(laps, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(hz, 1);
        Hz = hz;
        MinSpacingSteps = Math.Max(1, hz / RateHz);
        _entries = new TraceEntry[Math.Clamp(laps * EntriesPerLap, EntriesPerLap, MaxEntries)];
        _lapEnds = new int[Math.Max(1, laps)];
    }

    public int Hz { get; }

    /// <summary>Pas qui séparent deux états gardés hors passage de ligne.</summary>
    public int MinSpacingSteps { get; }

    public int Count => _count;

    /// <summary>Tours finis (passages de ligne comptés).</summary>
    public int Laps => _laps;

    /// <summary>Faux dès qu'un état n'a plus trouvé de place : les tours suivants ne sont plus vérifiables.</summary>
    public bool Overflowed { get; private set; }

    public ref readonly TraceEntry At(int index) => ref _entries[index];

    /// <summary>Indice du dernier état du tour <paramref name="lap"/> (1 pour le premier).</summary>
    public int LapEnd(int lap) => _lapEnds[lap - 1];

    /// <summary>Garde l'état s'il est assez loin du précédent ; faux sinon, ou si la trace est pleine.</summary>
    public bool Offer(long step, VehicleState state)
    {
        if (step < _lastStep + MinSpacingSteps) return false;
        return Add(step, state);
    }

    /// <summary>Garde l'état du passage de ligne (même s'il suit de près le précédent) et clôt le tour. Faux si la trace est pleine.</summary>
    public bool EndLap(long step, VehicleState state)
    {
        if (_laps >= _lapEnds.Length) return false;
        // Un état déjà gardé à ce pas ferme le tour tel quel ; sinon l'état du passage prend place, s'il est plus récent.
        if (_count == 0 || _entries[_count - 1].Step != step)
        {
            if (_count > 0 && step < _entries[_count - 1].Step) return false;
            if (!Add(step, state)) return false;
        }
        _lapEnds[_laps++] = _count - 1;
        return true;
    }

    private bool Add(long step, VehicleState state)
    {
        if (_count == _entries.Length)
        {
            Overflowed = true;
            return false;
        }
        _entries[_count++] = new TraceEntry(step, state);
        _lastStep = step;
        return true;
    }
}
