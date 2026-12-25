using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Session;

/// <summary>
/// Planification des adversaires du mode nouveau (contrat C2, étape 0 du pas) : un adversaire avance à
/// <c>min(550, F_joueur)</c> Hz par un accumulateur entier (pas de flottant) : <c>acc += F_adv ; si acc ≥ F_joueur : acc −= F_joueur, avancer</c>.
/// Le pas <c>dt_voiture</c> est le nombre entier de ticks écoulés depuis son dernier pas ; l'accumulateur de départ est
/// <c>(i × 618) mod F_joueur</c> pour l'adversaire d'indice <c>i</c>, ce qui répartit 16 à 18 voitures par tick à 1 000 Hz. Un adversaire
/// historique n'est pas planifié : il avance à chaque tick avec le pas de session (comportement d'avant). L'état de chaque voiture ne
/// dépend que de son indice et du tick : série et parallèle donnent les mêmes bits. Aucune allocation après la construction.
/// </summary>
internal sealed class OpponentScheduler : ISimulationStateStore
{
    private readonly int _playerHz, _opponentHz;
    private readonly bool[] _scheduled;
    private readonly int[] _accumulator, _ticksSinceStep;

    public OpponentScheduler(int playerHz, int capacity)
    {
        if (playerHz <= 0) throw new ArgumentOutOfRangeException(nameof(playerHz));
        _playerHz = playerHz;
        _opponentHz = FrequencyHz(playerHz);
        _scheduled = new bool[capacity];
        _accumulator = new int[capacity];
        _ticksSinceStep = new int[capacity];
        Reset();
    }

    /// <summary>Fréquence effective d'un adversaire du mode nouveau : <c>min(550, F_joueur)</c>.</summary>
    public static int FrequencyHz(int playerHz) => Math.Min(PhysicsModelRevision.OpponentHz, playerHz);

    /// <summary>Accumulateur de départ de l'adversaire <paramref name="index"/> : <c>(index × 618) mod F_joueur</c>.</summary>
    public static int InitialAccumulator(int index, int playerHz) => (int)((long)index * 618 % playerHz);

    /// <summary>Déclare l'adversaire <paramref name="index"/> du mode nouveau (planifié) ; les autres avancent à chaque tick.</summary>
    public void Schedule(int index) => _scheduled[index] = true;

    public bool IsScheduled(int index) => _scheduled[index];

    public void Reset()
    {
        for (int i = 0; i < _accumulator.Length; i++)
        {
            _accumulator[i] = InitialAccumulator(i, _playerHz);
            _ticksSinceStep[i] = 0;
        }
    }

    /// <summary>Ce que rendra le prochain <see cref="TryAdvance"/> de l'adversaire <paramref name="index"/>, sans compter le tick.</summary>
    public bool WillAdvance(int index, out int ticks)
    {
        if (!_scheduled[index]) { ticks = 1; return true; }
        ticks = _ticksSinceStep[index] + 1;
        return _accumulator[index] + _opponentHz >= _playerHz;
    }

    /// <summary>
    /// Compte un tick de session pour l'adversaire <paramref name="index"/> ; vrai s'il avance à ce tick, avec <paramref name="ticks"/> le nombre
    /// de ticks écoulés depuis son dernier pas (son <c>dt</c> est ce nombre fois le pas de session). Une voiture non planifiée avance toujours (1 tick).
    /// </summary>
    public bool TryAdvance(int index, out int ticks)
    {
        if (!_scheduled[index]) { ticks = 1; return true; }
        _ticksSinceStep[index]++;
        int accumulator = _accumulator[index] + _opponentHz;
        if (accumulator < _playerHz) { _accumulator[index] = accumulator; ticks = 0; return false; }
        _accumulator[index] = accumulator - _playerHz;
        ticks = _ticksSinceStep[index];
        _ticksSinceStep[index] = 0;
        return true;
    }

    /// <summary>Accumulateur de l'adversaire <paramref name="index"/> (contrôles).</summary>
    internal int Accumulator(int index) => _accumulator[index];

    /// <summary>Ticks écoulés depuis le dernier pas de l'adversaire <paramref name="index"/> (contrôles).</summary>
    internal int TicksSinceStep(int index) => _ticksSinceStep[index];

    public int StateSizeBytes => 2 * _accumulator.Length * sizeof(int);

    public void SaveState(Span<byte> destination)
    {
        StateWriter writer = new(destination);
        writer.WriteArray(_accumulator);
        writer.WriteArray(_ticksSinceStep);
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        StateReader reader = new(source);
        reader.ReadArray(_accumulator);
        reader.ReadArray(_ticksSinceStep);
    }
}
