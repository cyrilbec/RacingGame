using RacingGame.Physics.Track;

namespace RacingGame.Race.Protocol;

/// <summary>
/// Effets sur la piste de toutes les voitures du serveur pendant une fenêtre de <see cref="TrackEffectsPool.FlushSteps"/> pas : un journal d'eau
/// et un journal de gomme par voiture. Préalloué ; le serveur y écrit, la session le rejoue puis le rend.
/// </summary>
public sealed class TrackEffectsBatch
{
    public TrackEffectsBatch(int cars, int entriesPerCar)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cars);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(entriesPerCar);
        Water = new WheelVolumeJournal[cars];
        Rubber = new RubberDepositJournal[cars];
        for (int i = 0; i < cars; i++)
        {
            Water[i] = new WheelVolumeJournal(Math.Max(1, entriesPerCar / 2));
            Rubber[i] = new RubberDepositJournal(entriesPerCar);
        }
    }

    /// <summary>Pas de livraison demandé : le pas du serveur qui a clos la fenêtre.</summary>
    public long FlushStep { get; set; }

    public WheelVolumeJournal[] Water { get; }
    public RubberDepositJournal[] Rubber { get; }

    /// <summary>Vrai si aucune voiture n'a rien écrit.</summary>
    public bool IsEmpty
    {
        get
        {
            for (int i = 0; i < Water.Length; i++)
                if (Water[i].PassCount != 0 || Water[i].Count != 0 || Rubber[i].Count != 0) return false;
            return true;
        }
    }

    /// <summary>Entrées perdues faute de place depuis la construction.</summary>
    public long Overflow
    {
        get
        {
            long total = 0;
            for (int i = 0; i < Water.Length; i++) total += Water[i].Overflow + Rubber[i].Overflow;
            return total;
        }
    }

    public void Clear()
    {
        for (int i = 0; i < Water.Length; i++) { Water[i].Clear(); Rubber[i].Clear(); }
    }
}

/// <summary>
/// Emplacements préalloués de <see cref="TrackEffectsBatch"/>. Un seul thread : celui de la simulation. Un pool vide est compté dans
/// <see cref="EmptyCount"/> et <see cref="Rent"/> rend -1 (le lot est ignoré).
/// </summary>
public sealed class TrackEffectsPool
{
    private readonly TrackEffectsBatch[] _slots;
    private readonly bool[] _rented;

    public TrackEffectsPool(int slots, int cars, int entriesPerCar)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slots);
        _slots = new TrackEffectsBatch[slots];
        _rented = new bool[slots];
        for (int i = 0; i < slots; i++) _slots[i] = new TrackEffectsBatch(cars, entriesPerCar);
    }

    /// <summary>Pas entre deux livraisons : un quart de seconde simulée, au moins un pas.</summary>
    public static int FlushStepsFor(int frequencyHz) => Math.Max(1, frequencyHz / 4);

    /// <summary>⌈(latence + fenêtre) / fenêtre⌉ + 2 emplacements.</summary>
    public static int SlotsFor(int latencySteps, int flushSteps) => (latencySteps + 2 * flushSteps - 1) / flushSteps + 2;

    /// <summary>Entrées d'un journal de gomme par voiture : 4 roues × pas de la fenêtre × 2 (dépôt et débris).</summary>
    public static int EntriesPerCar(int flushSteps, int opponentHz, int frequencyHz) =>
        4 * (int)((flushSteps * (long)opponentHz + frequencyHz - 1) / frequencyHz) * 2;

    public int Count => _slots.Length;

    /// <summary>Fois où <see cref="Rent"/> n'a trouvé aucun emplacement libre.</summary>
    public long EmptyCount { get; private set; }

    public TrackEffectsBatch this[int slot] => _slots[slot];

    /// <summary>Entrées perdues faute de place dans tous les emplacements.</summary>
    public long Overflow
    {
        get
        {
            long total = 0;
            for (int i = 0; i < _slots.Length; i++) total += _slots[i].Overflow;
            return total;
        }
    }

    /// <summary>Premier emplacement libre, ou -1 (compté).</summary>
    public int Rent()
    {
        for (int i = 0; i < _rented.Length; i++)
        {
            if (_rented[i]) continue;
            _rented[i] = true;
            return i;
        }
        EmptyCount++;
        return -1;
    }

    /// <summary>Vide l'emplacement et le rend.</summary>
    public void Return(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length) return;
        _slots[slot].Clear();
        _rented[slot] = false;
    }

    /// <summary>Tous les emplacements libres et vides.</summary>
    public void Reset()
    {
        for (int i = 0; i < _slots.Length; i++) { _slots[i].Clear(); _rented[i] = false; }
    }
}
