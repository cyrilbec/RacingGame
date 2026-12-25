using System.Collections.Concurrent;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>Entries stored in preallocated blocks: the simulation thread appends without allocating, the main thread supplies the blocks.</summary>
internal sealed partial class BlockLog<T>(int blockLength, int tableLength) where T : struct
{
    private readonly ConcurrentQueue<T[]> _reserve = new();
    private T[][] _blocks = new T[tableLength][];
    private int _blockCount;
    private int _count;

    public int Count => _count;
    public int BlockLength => blockLength;
    public int FreeBlocks => _reserve.Count;
    public long Dropped { get; private set; }

    /// <summary>Main thread: completes the reserve to <paramref name="minimumFree"/> blocks.</summary>
    public void Replenish(int minimumFree)
    {
        while (_reserve.Count < minimumFree) _reserve.Enqueue(new T[blockLength]);
    }

    public bool TryAppend(in T value)
    {
        int block = _count / blockLength;
        if (block >= _blockCount)
        {
            if (_blockCount == _blocks.Length || !_reserve.TryDequeue(out T[]? fresh)) { Dropped++; return false; }
            _blocks[_blockCount++] = fresh;
        }
        _blocks[block][_count % blockLength] = value;
        _count++;
        return true;
    }

    /// <summary>The logged entry at <paramref name="index"/>.</summary>
    public ref T At(int index) => ref _blocks[index / blockLength][index % blockLength];

    /// <summary>Hands the content over (blocks and count) and restarts empty, with a new table of blocks (called at a reset, not in a step).</summary>
    public (T[][] Blocks, int BlockCount, int Count) Detach()
    {
        (T[][] Blocks, int BlockCount, int Count) taken = (_blocks, _blockCount, _count);
        _blocks = new T[tableLength][];
        _blockCount = 0;
        _count = 0;
        return taken;
    }

    public void ReturnBlocks(T[][] blocks, int blockCount, int cap)
    {
        for (int i = 0; i < blockCount; i++)
            if (_reserve.Count < cap) _reserve.Enqueue(blocks[i]);
    }
}

/// <summary>A finished attempt of the recorder, taken by the main thread with <see cref="HybridReplayRecorder.TryTakeCompleted"/> and given back after its writing.</summary>
public sealed class HybridAttempt
{
    internal long Attempt;
    internal (HybridStateSample[][] Blocks, int BlockCount, int Count) States;
    internal (HybridContactEntry[][] Blocks, int BlockCount, int Count) Contacts;
    internal (EffectHeader[][] Blocks, int BlockCount, int Count) Headers;
    internal (EffectCell[][] Blocks, int BlockCount, int Count) Cells;
    internal (HybridWakeEntry[][] Blocks, int BlockCount, int Count) Wakes;
    internal (HybridCorrectionEntry[][] Blocks, int BlockCount, int Count) Corrections;
    internal (HybridMobileEntry[][] Blocks, int BlockCount, int Count) Mobiles;
    internal (HybridBarrierEntry[][] Blocks, int BlockCount, int Count) Barriers;
    internal int Interval;

    public long AttemptNumber => Attempt;

    public bool IsEmpty => States.Count == 0 && Contacts.Count == 0 && Headers.Count == 0 && Wakes.Count == 0 && Corrections.Count == 0 && Mobiles.Count == 0 && Barriers.Count == 0;
}

internal struct EffectHeader
{
    public long Step;
    public int RubberCount, WaterCount;
}

internal struct EffectCell
{
    public int Index;
    public float A, B, C;
}

/// <summary>
/// Records what the commands of the player do not hold of a race against other cars: the sampled states of every car, the contacts of the player
/// and the cells the others wrote on the track. Preallocated like <see cref="ReplayRecorder"/>: no allocation in the step once the main thread has supplied the blocks.
/// Without a recorder the session pays nothing and its bits do not change.
/// </summary>
public sealed partial class HybridReplayRecorder
{
    public const int BlockLength = 1024;
    private const int CompletedCapacity = 4;

    private readonly BlockLog<HybridStateSample> _states = new(BlockLength, 8192);
    private readonly BlockLog<HybridContactEntry> _contacts = new(BlockLength, 256);
    private readonly BlockLog<EffectHeader> _headers = new(BlockLength, 1024);
    private readonly BlockLog<EffectCell> _cells = new(BlockLength, 8192);
    private readonly BlockLog<HybridWakeEntry> _wakes = new(BlockLength, 1024);
    private readonly BlockLog<HybridCorrectionEntry> _corrections = new(BlockLength, 64);
    private readonly BlockLog<HybridMobileEntry> _mobiles = new(BlockLength, 256);
    private readonly BlockLog<HybridBarrierEntry> _barriers = new(BlockLength, 256);
    private readonly HybridAttempt?[] _completed = new HybridAttempt?[CompletedCapacity];
    private readonly ConcurrentQueue<HybridAttempt> _spareAttempts = new();
    private readonly CarDescription?[] _descriptions = new CarDescription?[32];
    private int _head, _tail;
    private int _intervalSteps = 1;
    private int _reserveCap = 16;
    private long _attempt;
    private int _pendingRubber, _pendingWater;
    private int _headerIndex = -1;
    private long _droppedAttempts;

    public HybridReplayRecorder()
    {
        for (int i = 0; i < CompletedCapacity; i++) _spareAttempts.Enqueue(new HybridAttempt());
    }

    /// <summary>Sampling interval of the states (player: one every this many steps; other cars: at most one and a half apart), set from the frequency of the session.</summary>
    public int StateIntervalSteps
    {
        get => _intervalSteps;
        set => _intervalSteps = Math.Max(1, value);
    }

    /// <summary>Entries lost for lack of a preallocated block (all logs together).</summary>
    public long Dropped => _states.Dropped + _contacts.Dropped + _headers.Dropped + _cells.Dropped + _wakes.Dropped + _mobiles.Dropped + _barriers.Dropped;

    public long DroppedAttempts => Volatile.Read(ref _droppedAttempts);

    public int StateCount => _states.Count;
    public int ContactCount => _contacts.Count;
    public int EffectApplicationCount => _headers.Count;
    public int EffectCellCount => _cells.Count;
    public int WakeCount => _wakes.Count;
    public int MobileCount => _mobiles.Count;
    public int BarrierCount => _barriers.Count;

    /// <summary>Description of the car <paramref name="participantId"/>, as the server published it.</summary>
    public void NoteDescription(int participantId, in CarDescription description)
    {
        if ((uint)participantId < (uint)_descriptions.Length) _descriptions[participantId] = description;
    }

    public CarDescription? Description(int participantId) => (uint)participantId < (uint)_descriptions.Length ? _descriptions[participantId] : null;

    /// <summary>Main thread: supplies the blocks that cover about <paramref name="seconds"/> of race with <paramref name="cars"/> cars at <paramref name="hz"/>.</summary>
    public void Prefill(int hz, int cars, int seconds)
    {
        StateIntervalSteps = HybridReplayData.IntervalFor(hz);
        long samples = (long)cars * (hz / _intervalSteps + 1) * seconds;
        int stateBlocks = (int)Math.Min(1024, samples / BlockLength + 2);
        _reserveCap = stateBlocks;
        _states.Replenish(stateBlocks);
        _contacts.Replenish(16);
        _headers.Replenish(4);
        _cells.Replenish(Math.Min(256, 4 + seconds / 4 * 2));
        _wakes.Replenish(Math.Min(256, 4 + seconds / 2));
        _corrections.Replenish(2);
        _mobiles.Replenish(2);
        _barriers.Replenish(2);
    }

    /// <summary>Main thread: keeps a few blocks ahead.</summary>
    public void Replenish()
    {
        _states.Replenish(8);
        _contacts.Replenish(8);
        _headers.Replenish(2);
        _cells.Replenish(24);
        _wakes.Replenish(4);
        _corrections.Replenish(2);
        _mobiles.Replenish(2);
        _barriers.Replenish(2);
    }

    /// <summary>Simulation thread, at a reset: closes the attempt in progress (if it recorded something) and starts the attempt <paramref name="attempt"/>.</summary>
    public void Reset(long attempt)
    {
        if (_states.Count + _contacts.Count + _headers.Count + _wakes.Count + _corrections.Count + _mobiles.Count + _barriers.Count > 0) Complete();
        _attempt = attempt;
        _pendingRubber = _pendingWater = 0;
        _headerIndex = -1;
    }

    private void Complete()
    {
        int tail = _tail;
        if (tail - Volatile.Read(ref _head) < CompletedCapacity && _spareAttempts.TryDequeue(out HybridAttempt? slot))
        {
            slot.Attempt = _attempt;
            slot.Interval = _intervalSteps;
            slot.States = _states.Detach();
            slot.Contacts = _contacts.Detach();
            slot.Headers = _headers.Detach();
            slot.Cells = _cells.Detach();
            slot.Wakes = _wakes.Detach();
            slot.Corrections = _corrections.Detach();
            slot.Mobiles = _mobiles.Detach();
            slot.Barriers = _barriers.Detach();
            _completed[tail % CompletedCapacity] = slot;
            Volatile.Write(ref _tail, tail + 1);
        }
        else
        {
            // Nobody took the earlier attempts: this one is lost, its blocks serve the next.
            Interlocked.Increment(ref _droppedAttempts);
            if (Volatile.Read(ref _snapshots) > 0)
            {
                // Un instantané lit encore les blocs : ceux-ci sont abandonnés au lieu d'être réécrits.
                _states.Detach(); _contacts.Detach(); _headers.Detach(); _cells.Detach();
                _wakes.Detach(); _corrections.Detach(); _mobiles.Detach(); _barriers.Detach();
                return;
            }
            var states = _states.Detach(); _states.ReturnBlocks(states.Blocks, states.BlockCount, _reserveCap);
            var contacts = _contacts.Detach(); _contacts.ReturnBlocks(contacts.Blocks, contacts.BlockCount, 64);
            var headers = _headers.Detach(); _headers.ReturnBlocks(headers.Blocks, headers.BlockCount, 64);
            var cells = _cells.Detach(); _cells.ReturnBlocks(cells.Blocks, cells.BlockCount, 256);
            var wakes = _wakes.Detach(); _wakes.ReturnBlocks(wakes.Blocks, wakes.BlockCount, 64);
            var corrections = _corrections.Detach(); _corrections.ReturnBlocks(corrections.Blocks, corrections.BlockCount, 8);
            var mobiles = _mobiles.Detach(); _mobiles.ReturnBlocks(mobiles.Blocks, mobiles.BlockCount, 16);
            var barriers = _barriers.Detach(); _barriers.ReturnBlocks(barriers.Blocks, barriers.BlockCount, 16);
        }
    }

    /// <summary>Simulation thread: one car at a sampled step (<paramref name="step"/> % interval = 0).</summary>
    public void RecordState(long step, byte car, in OpponentState state, Vector3 angularVelocity, float station = float.NaN)
    {
        HybridStateSample sample = HybridStateSample.Quantize((int)step, car, in state, angularVelocity);
        sample.Station = station;
        _states.TryAppend(sample);
    }

    /// <summary>Simulation thread: the waiting contact of the player after the resolution of <paramref name="step"/>.</summary>
    public void PlayerCarContactRecorded(long step, in PendingContactState state) =>
        _contacts.TryAppend(new HybridContactEntry(step, state));

    /// <summary>Simulation thread: the wake the player is in, from <paramref name="step"/> until the next entry (called when it changes).</summary>
    public void PlayerWakeRecorded(long step, in AeroWake wake) => _wakes.TryAppend(new HybridWakeEntry(step, wake));

    /// <summary>
    /// Simulation thread: the state of the solver of the player after a rollback switch at the start of <paramref name="step"/> (format 8). The copy of the bytes
    /// allocates, once per switch and only while a recorder is attached.
    /// </summary>
    public void PlayerCorrectionRecorded(long step, ReadOnlySpan<byte> state) =>
        _corrections.TryAppend(new HybridCorrectionEntry(step, state.ToArray()));

    /// <summary>Simulation thread (format 9): a mobile object the other cars touched at <paramref name="step"/>, after their contacts and before the update of the world.</summary>
    public void MobileTouchedRecorded(long step, int index, Vector3 velocity, Vector3 angularVelocity, float normalImpulse) =>
        _mobiles.TryAppend(new HybridMobileEntry(step, index, velocity, angularVelocity, normalImpulse));

    /// <summary>Simulation thread (format 9): a tire barrier resolved at <paramref name="step"/> with the contact of another car, with the impulse the player received (if it took part).</summary>
    public void TireBarrierRecorded(long step, int index, float compression, float peak, bool hasPlayerImpulse, Vector3 point, Vector3 impulse) =>
        _barriers.TryAppend(new HybridBarrierEntry(step, index, compression, peak, hasPlayerImpulse, point, impulse));

    /// <summary>Simulation thread: opens the record of the cells written by a batch of effects applied at <paramref name="step"/>.</summary>
    public void BeginEffects(long step)
    {
        _pendingRubber = _pendingWater = 0;
        _headerIndex = _headers.TryAppend(new EffectHeader { Step = step }) ? _headers.Count - 1 : -1;
    }

    public void AddRubberCell(int index, in RubberCell cell)
    {
        if (_headerIndex < 0 || !_cells.TryAppend(new EffectCell { Index = index, A = cell.Rubber, B = cell.Marbles, C = cell.Debris })) return;
        _pendingRubber++;
    }

    public void AddWaterCell(int index, in WaterCell cell)
    {
        if (_headerIndex < 0 || !_cells.TryAppend(new EffectCell { Index = index, A = cell.DepthMeters })) return;
        _pendingWater++;
    }

    /// <summary>Closes the record opened by <see cref="BeginEffects"/>. The cells of the rubber come first, then those of the water.</summary>
    public void EndEffects()
    {
        if (_headerIndex < 0) return;
        ref EffectHeader header = ref _headers.At(_headerIndex);
        header.RubberCount = _pendingRubber;
        header.WaterCount = _pendingWater;
        _headerIndex = -1;
    }

    /// <summary>
    /// Closes the attempt in progress where it stands and takes it: a client that arrived writes its replay at that step without a reset. The recorder starts a new, empty
    /// attempt under the same number; null if nothing was recorded or the completed queue is full.
    /// </summary>
    public HybridAttempt? Seal()
    {
        if (DrainCompleted(null) is { } stale) Return(stale);
        Reset(_attempt);
        return DrainCompleted(null);
    }

    // Takes every finished attempt, gives back all but the newest and returns it.
    private HybridAttempt? DrainCompleted(HybridAttempt? latest)
    {
        while (TryTakeCompleted(out HybridAttempt? attempt))
        {
            if (latest is not null) Return(latest);
            latest = attempt;
        }
        return latest;
    }

    /// <summary>Main thread: takes the oldest finished attempt, if any.</summary>
    public bool TryTakeCompleted(out HybridAttempt? attempt)
    {
        int head = _head;
        if (head == Volatile.Read(ref _tail)) { attempt = null; return false; }
        int slot = head % CompletedCapacity;
        attempt = _completed[slot];
        _completed[slot] = null;
        Volatile.Write(ref _head, head + 1);
        return true;
    }

    /// <summary>Gives the blocks of an attempt back (after its writing or when it is not written).</summary>
    public void Return(HybridAttempt attempt)
    {
        if (Volatile.Read(ref _snapshots) > 0)
        {
            Recycle(attempt);
            return;
        }
        _states.ReturnBlocks(attempt.States.Blocks, attempt.States.BlockCount, _reserveCap);
        _contacts.ReturnBlocks(attempt.Contacts.Blocks, attempt.Contacts.BlockCount, 64);
        _headers.ReturnBlocks(attempt.Headers.Blocks, attempt.Headers.BlockCount, 64);
        _cells.ReturnBlocks(attempt.Cells.Blocks, attempt.Cells.BlockCount, 256);
        _wakes.ReturnBlocks(attempt.Wakes.Blocks, attempt.Wakes.BlockCount, 64);
        _corrections.ReturnBlocks(attempt.Corrections.Blocks, attempt.Corrections.BlockCount, 8);
        _mobiles.ReturnBlocks(attempt.Mobiles.Blocks, attempt.Mobiles.BlockCount, 16);
        _barriers.ReturnBlocks(attempt.Barriers.Blocks, attempt.Barriers.BlockCount, 16);
        Recycle(attempt);
    }

    private void Recycle(HybridAttempt attempt)
    {
        attempt.Corrections = default; attempt.Mobiles = default; attempt.Barriers = default;
        attempt.States = default; attempt.Contacts = default; attempt.Headers = default; attempt.Cells = default; attempt.Wakes = default;
        _spareAttempts.Enqueue(attempt);
    }

    /// <summary>Flattens a finished attempt into the data written in the replay (any thread; allocates).</summary>
    public HybridReplayData ToData(HybridAttempt attempt, IReadOnlyList<HybridParticipant> participants, in HybridTrackFootprint footprint = default)
    {
        HybridStateSample[] states = new HybridStateSample[attempt.States.Count];
        for (int i = 0; i < states.Length; i++)
            states[i] = attempt.States.Blocks[i / BlockLength][i % BlockLength];
        HybridContactEntry[] contacts = new HybridContactEntry[attempt.Contacts.Count];
        for (int i = 0; i < contacts.Length; i++)
            contacts[i] = attempt.Contacts.Blocks[i / BlockLength][i % BlockLength];
        HybridWakeEntry[] wakes = new HybridWakeEntry[attempt.Wakes.Count];
        for (int i = 0; i < wakes.Length; i++)
            wakes[i] = attempt.Wakes.Blocks[i / BlockLength][i % BlockLength];
        HybridCorrectionEntry[] corrections = new HybridCorrectionEntry[attempt.Corrections.Count];
        for (int i = 0; i < corrections.Length; i++)
            corrections[i] = attempt.Corrections.Blocks[i / BlockLength][i % BlockLength];
        HybridMobileEntry[] mobiles = new HybridMobileEntry[attempt.Mobiles.Count];
        for (int i = 0; i < mobiles.Length; i++)
            mobiles[i] = attempt.Mobiles.Blocks[i / BlockLength][i % BlockLength];
        HybridBarrierEntry[] barriers = new HybridBarrierEntry[attempt.Barriers.Count];
        for (int i = 0; i < barriers.Length; i++)
            barriers[i] = attempt.Barriers.Blocks[i / BlockLength][i % BlockLength];
        HybridEffectEntry[] effects = new HybridEffectEntry[attempt.Headers.Count];
        int cell = 0;
        for (int i = 0; i < effects.Length; i++)
        {
            EffectHeader header = attempt.Headers.Blocks[i / BlockLength][i % BlockLength];
            int[] rubberCells = new int[header.RubberCount];
            RubberCell[] rubber = new RubberCell[header.RubberCount];
            for (int k = 0; k < rubber.Length; k++, cell++)
            {
                EffectCell c = attempt.Cells.Blocks[cell / BlockLength][cell % BlockLength];
                rubberCells[k] = c.Index;
                rubber[k] = new RubberCell(c.A, c.B, c.C);
            }
            int[] waterCells = new int[header.WaterCount];
            WaterCell[] water = new WaterCell[header.WaterCount];
            for (int k = 0; k < water.Length; k++, cell++)
            {
                EffectCell c = attempt.Cells.Blocks[cell / BlockLength][cell % BlockLength];
                waterCells[k] = c.Index;
                water[k] = new WaterCell(c.A);
            }
            // Sorted by index: the order of writing within an application does not matter, and the indices then differ by little.
            Array.Sort(rubberCells, rubber);
            Array.Sort(waterCells, water);
            effects[i] = new HybridEffectEntry(header.Step, rubberCells, rubber, waterCells, water);
        }
        if (footprint.Rubber is not null || footprint.Water is not null) effects = HybridEffectFilter.Apply(effects, states, attempt.Interval, in footprint);
        return new HybridReplayData(attempt.Interval, participants, states, contacts, effects, wakes, corrections, mobiles, barriers);
    }
}
