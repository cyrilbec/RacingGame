using System.Collections.Concurrent;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>
/// Un essai fini remis au thread principal par <see cref="ReplayRecorder.TryTakeCompleted"/> : blocs de commandes (les
/// <see cref="Count"/> premières commandes, bloc après bloc) et grille de gomme du départ de l'essai. À rendre par
/// <see cref="ReplayRecorder.Return"/> une fois écrit.
/// </summary>
public readonly record struct RecordedAttempt(long Attempt, DriverInputs[][] Blocks, int BlockCount, int Count, bool IsTruncated,
    RubberGrid? RubberStart = null);

/// <summary>
/// Décorateur qui enregistre la commande de chaque pas d'une autre source, sans la modifier. Un <see cref="PhysicsSession"/>
/// qui n'en reçoit pas ne paie rien : l'enregistrement n'existe que si l'appelant enveloppe sa source.
/// Les commandes sont rangées dans des blocs de <see cref="BlockLength"/> pas. Le thread de simulation ne fait jamais
/// <c>new</c> (avec <c>growOnDemand</c> faux) : il prend ses blocs dans une réserve que le thread principal remplit
/// (<see cref="Replenish"/>) et lui remet les essais finis (<see cref="TryTakeCompleted"/>, <see cref="Return"/>).
/// </summary>
public sealed partial class ReplayRecorder : IDriverCommandSource
{
    public const int BlockLength = 1024;
    /// <summary>Environ une heure à 1 000 Hz.</summary>
    public const int MaxBlocks = 3600;

    private const int SpareArrays = 2;
    private const int CompletedCapacity = 4;
    private const int DefaultReserveCap = 16;

    private readonly IDriverCommandSource _inner;
    private readonly bool _growOnDemand;
    private readonly ConcurrentQueue<DriverInputs[]> _reserve = new();
    private readonly ConcurrentQueue<DriverInputs[][]> _spareArrays = new();
    private readonly RecordedAttempt[] _completed = new RecordedAttempt[CompletedCapacity];
    private int _head, _tail;
    private int _reserveCap = DefaultReserveCap;

    private DriverInputs[][] _blocks = new DriverInputs[MaxBlocks][];
    private int _blockCount;
    private int _count;
    private bool _truncated;
    private long _attempt;
    private RubberGrid? _rubberStart;
    private long _truncatedAttempts, _droppedAttempts;

    /// <param name="inner">Source enveloppée.</param>
    /// <param name="initialCapacity">Conservé pour les appelants hors ligne ; les blocs sont alloués à la demande.</param>
    /// <param name="growOnDemand">
    /// Vrai (hors ligne, scénarios) : un bloc manquant est alloué. Faux (hôte) : un bloc manquant arrête l'enregistrement de l'essai
    /// (<see cref="IsTruncated"/>), sans allocation.
    /// </param>
    public ReplayRecorder(IDriverCommandSource inner, int initialCapacity = 0, bool growOnDemand = true)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _growOnDemand = growOnDemand;
        for (int i = 0; i < SpareArrays; i++) _spareArrays.Enqueue(new DriverInputs[MaxBlocks][]);
    }

    public bool UsesTarmacAssist => _inner.UsesTarmacAssist;
    public float SteeringLockExcessRadians => _inner.SteeringLockExcessRadians;
    public long SteeringReadTimestamp => _inner.SteeringReadTimestamp;

    /// <summary>Lit, au <see cref="Reset"/>, la grille de gomme du départ du nouvel essai (posée avant le reset par la session).</summary>
    public Func<RubberGrid?>? RubberStartProvider { get; set; }

    /// <summary>Nombre de commandes enregistrées depuis le dernier <see cref="Reset"/>.</summary>
    public int Count => _count;

    /// <summary>Vrai si l'essai courant s'est arrêté faute de bloc libre.</summary>
    public bool IsTruncated => _truncated;

    /// <summary>Essais arrêtés faute de bloc, depuis la création.</summary>
    public long TruncatedAttempts => Volatile.Read(ref _truncatedAttempts);

    /// <summary>Essais finis perdus faute de place dans la file ou de tableau libre (le thread principal ne les prenait pas).</summary>
    public long DroppedAttempts => Volatile.Read(ref _droppedAttempts);

    /// <summary>Blocs libres dans la réserve.</summary>
    public int FreeBlocks => _reserve.Count;

    /// <summary>
    /// Thread principal : complète la réserve jusqu'à <paramref name="minimumFree"/> blocs libres. Seul appel qui alloue.
    /// </summary>
    public void Replenish(int minimumFree = 4)
    {
        while (_reserve.Count < minimumFree) _reserve.Enqueue(new DriverInputs[BlockLength]);
    }

    /// <summary>
    /// Nombre de blocs que <see cref="Return"/> garde dans la réserve (16 par défaut). L'hôte le porte au nombre de blocs préremplis
    /// pour que les essais écrits rendent leurs blocs au lieu de les abandonner au ramasse-miettes.
    /// </summary>
    public int ReserveCap
    {
        get => Volatile.Read(ref _reserveCap);
        set => Volatile.Write(ref _reserveCap, Math.Max(DefaultReserveCap, value));
    }

    /// <summary>Relaie le reset à la source enveloppée, remet l'essai fini au thread principal et démarre un nouvel enregistrement.</summary>
    public void Reset()
    {
        _inner.Reset();
        if (_count > 0) Complete();
        _count = 0;
        _truncated = false;
        _rubberStart = RubberStartProvider?.Invoke();
    }

    private void Complete()
    {
        int tail = _tail;
        if (tail - Volatile.Read(ref _head) < CompletedCapacity && _spareArrays.TryDequeue(out DriverInputs[][]? fresh))
        {
            _completed[tail % CompletedCapacity] = new RecordedAttempt(_attempt, _blocks, _blockCount, _count, _truncated, _rubberStart);
            Volatile.Write(ref _tail, tail + 1);
            _blocks = fresh;
            _blockCount = 0;
        }
        else
        {
            // Personne n'a pris les essais précédents : celui-ci est perdu, ses blocs servent au suivant.
            Interlocked.Increment(ref _droppedAttempts);
            // Un instantané lit encore ces blocs : ils sont abandonnés au lieu d'être réécrits.
            if (Volatile.Read(ref _snapshots) > 0)
            {
                Array.Clear(_blocks, 0, _blockCount);
                _blockCount = 0;
            }
        }
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        DriverInputs command = _inner.GetCommand(in step, in observation);
        Record(in step, command);
        return command;
    }

    /// <summary>Enregistre une commande imposée par la session (voiture retenue à l'arrivée en cours de course) : le pilote n'est pas interrogé, le replay la rejoue telle quelle.</summary>
    public void RecordImposed(in DriverStep step, DriverInputs command) => Record(in step, command);

    private void Record(in DriverStep step, DriverInputs command)
    {
        long index = step.StepNumber - 1;
        if (index < 0 || index > _count)
        {
            if (_truncated && index > _count) return;
            throw new InvalidOperationException(
                $"Le pas {step.StepNumber} ne suit pas les {_count} commandes enregistrées : l'enregistrement doit commencer au pas 1 après un Reset.");
        }
        // Une même demande répétée remplace la précédente : la dernière commande servie au solveur fait foi.
        if (index < _count)
        {
            _count = (int)index;
            _truncated = false;
        }
        int block = _count / BlockLength;
        if (block >= _blockCount && !TryAddBlock())
        {
            if (!_truncated)
            {
                _truncated = true;
                Interlocked.Increment(ref _truncatedAttempts);
            }
            return;
        }
        _attempt = step.Attempt;
        _blocks[block][_count % BlockLength] = command;
        _count++;
    }

    private bool TryAddBlock()
    {
        if (_blockCount >= MaxBlocks) return false;
        if (_reserve.TryDequeue(out DriverInputs[]? block)) _blocks[_blockCount++] = block;
        else if (_growOnDemand) _blocks[_blockCount++] = new DriverInputs[BlockLength];
        else return false;
        return true;
    }

    /// <summary>Thread principal : prend l'essai fini le plus ancien, s'il y en a un.</summary>
    public bool TryTakeCompleted(out RecordedAttempt attempt)
    {
        int head = _head;
        if (head == Volatile.Read(ref _tail))
        {
            attempt = default;
            return false;
        }
        int slot = head % CompletedCapacity;
        attempt = _completed[slot];
        _completed[slot] = default;
        Volatile.Write(ref _head, head + 1);
        return true;
    }

    /// <summary>Rend les blocs d'un essai écrit à la réserve (au-delà de quelques blocs, ils vont au ramasse-miettes) et son tableau au pool.</summary>
    public void Return(in RecordedAttempt attempt)
    {
        DriverInputs[][] blocks = attempt.Blocks;
        // Tant qu'un instantané est tenu, aucun bloc ne revient à la réserve (ils vont au ramasse-miettes).
        int cap = Volatile.Read(ref _snapshots) > 0 ? 0 : ReserveCap;
        for (int i = 0; i < attempt.BlockCount; i++)
        {
            if (_reserve.Count < cap) _reserve.Enqueue(blocks[i]);
        }
        Array.Clear(blocks, 0, attempt.BlockCount);
        _spareArrays.Enqueue(blocks);
    }

    /// <summary>Fige l'enregistrement courant en un replay ; l'enregistreur peut continuer ou être réinitialisé ensuite.</summary>
    public ReplayFile ToFile(ReplayHeader header, in VehicleSpawn spawn, RubberGrid? rubberStart = null, float rubberLevel = 0f) =>
        new(header, spawn, Flatten(_blocks, _count), rubberStart, rubberLevel);

    /// <summary>Fige un essai fini remis par <see cref="TryTakeCompleted"/> (utilisable hors du thread principal).</summary>
    public ReplayFile ToFile(in RecordedAttempt attempt, ReplayHeader header, in VehicleSpawn spawn, RubberGrid? rubberStart = null,
        float rubberLevel = 0f) =>
        new(header, spawn, Flatten(attempt.Blocks, attempt.Count), rubberStart, rubberLevel);

    internal static DriverInputs[] Flatten(DriverInputs[][] blocks, int count)
    {
        DriverInputs[] commands = new DriverInputs[count];
        for (int offset = 0, block = 0; offset < count; offset += BlockLength, block++)
            Array.Copy(blocks[block], 0, commands, offset, Math.Min(BlockLength, count - offset));
        return commands;
    }
}
