using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Historique du joueur (contrat-rollback.md, section 2) : anneau préalloué d'entrées, une par pas, écrite au début du pas avant le solveur.
/// Chaque entrée garde l'état du solveur, les commandes données au pas et le contact en attente qu'il applique. Aucune allocation après la construction.
/// </summary>
internal sealed class PlayerHistory
{
    private readonly byte[][] _states;
    private readonly DriverInputs[] _inputs;
    private readonly PendingContactState[] _pending;
    private long _recordedStep;
    private long _firstStep = 1;

    public PlayerHistory(int capacity, int stateSizeBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(stateSizeBytes, 1);
        Capacity = capacity;
        StateSizeBytes = stateSizeBytes;
        _states = new byte[capacity][];
        for (int i = 0; i < capacity; i++) _states[i] = new byte[stateSizeBytes];
        _inputs = new DriverInputs[capacity];
        _pending = new PendingContactState[capacity];
    }

    public int Capacity { get; }
    public int StateSizeBytes { get; }

    /// <summary>Dernier pas enregistré (0 : aucun). Écrit après l'entrée, lisible d'un autre thread.</summary>
    public long RecordedStep => Volatile.Read(ref _recordedStep);

    /// <summary>Oublie les entrées : le prochain pas enregistré est <paramref name="firstStep"/>.</summary>
    public void Reset(long firstStep = 1)
    {
        _firstStep = firstStep;
        Volatile.Write(ref _recordedStep, firstStep - 1);
    }

    /// <summary>Les entrées avant <paramref name="step"/> ne sont plus lisibles (un travail abandonné a pu les laisser à moitié réécrites).</summary>
    public void ForgetBefore(long step)
    {
        if (step > _firstStep) _firstStep = step;
    }

    /// <summary>Une entrée s est lisible tant que <c>RecordedStep − s &lt; Capacity − 1</c>, depuis le premier pas enregistré.</summary>
    public bool IsReadable(long step) => IsReadable(step, RecordedStep);

    /// <summary>Lisibilité de <paramref name="step"/> quand le dernier pas enregistré est <paramref name="recordedStep"/>.</summary>
    public bool IsReadable(long step, long recordedStep) => step >= _firstStep && step <= recordedStep && recordedStep - step < Capacity - 1;

    private int Slot(long step) => (int)(step % Capacity);

    public Span<byte> StateOf(long step) => _states[Slot(step)];
    public ref DriverInputs InputsOf(long step) => ref _inputs[Slot(step)];
    public ref PendingContactState PendingOf(long step) => ref _pending[Slot(step)];

    /// <summary>Publie le pas <paramref name="step"/> (enregistrer d'abord son entrée).</summary>
    public void Commit(long step) => Volatile.Write(ref _recordedStep, step);
}
