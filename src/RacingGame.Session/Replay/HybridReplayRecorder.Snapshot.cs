namespace RacingGame.Session.Replay;

public sealed partial class HybridReplayRecorder
{
    private int _snapshots;

    /// <summary>
    /// Main thread: what the attempt <paramref name="attemptNumber"/> in progress recorded up to the published step <paramref name="step"/>,
    /// readable while the recorder goes on. To give to <see cref="ToData"/>, then <see cref="ReleaseSnapshot"/> (never to <see cref="Return"/>).
    /// Null if the attempt is no longer the current one.
    /// </summary>
    public HybridAttempt? TrySnapshot(long attemptNumber, long step)
    {
        if (_attempt != attemptNumber) return null;
        Interlocked.Increment(ref _snapshots);
        HybridAttempt snapshot = new()
        {
            Attempt = attemptNumber,
            Interval = _intervalSteps,
            States = _states.Snapshot(step, static (in HybridStateSample e) => e.Step),
            Contacts = _contacts.Snapshot(step, static (in HybridContactEntry e) => e.Step),
            Headers = _headers.Snapshot(step, static (in EffectHeader e) => e.Step),
            Wakes = _wakes.Snapshot(step, static (in HybridWakeEntry e) => e.Step),
            Corrections = _corrections.Snapshot(step, static (in HybridCorrectionEntry e) => e.Step),
            Mobiles = _mobiles.Snapshot(step, static (in HybridMobileEntry e) => e.Step),
            Barriers = _barriers.Snapshot(step, static (in HybridBarrierEntry e) => e.Step),
        };
        // The cells follow their headers: those of the kept headers, in order.
        int cells = 0;
        for (int i = 0; i < snapshot.Headers.Count; i++)
        {
            EffectHeader header = snapshot.Headers.Blocks[i / BlockLength][i % BlockLength];
            cells += header.RubberCount + header.WaterCount;
        }
        snapshot.Cells = _cells.Snapshot(cells);
        // A reset during the copy changed the attempt: the recorder hands it over through TryTakeCompleted.
        if (_attempt == attemptNumber) return snapshot;
        ReleaseSnapshot();
        return null;
    }

    /// <summary>Main thread: copy of a finished attempt, before it is given back by <see cref="Return"/>.</summary>
    public HybridAttempt Snapshot(HybridAttempt completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        Interlocked.Increment(ref _snapshots);
        return new HybridAttempt
        {
            Attempt = completed.Attempt,
            Interval = completed.Interval,
            States = Copy(completed.States),
            Contacts = Copy(completed.Contacts),
            Headers = Copy(completed.Headers),
            Cells = Copy(completed.Cells),
            Wakes = Copy(completed.Wakes),
            Corrections = Copy(completed.Corrections),
            Mobiles = Copy(completed.Mobiles),
            Barriers = Copy(completed.Barriers),
        };

        static (T[][], int, int) Copy<T>((T[][] Blocks, int BlockCount, int Count) log) => ([.. log.Blocks.AsSpan(0, log.BlockCount)], log.BlockCount, log.Count);
    }

    /// <summary>Ends a snapshot: the recorder reuses its blocks again once none is left.</summary>
    public void ReleaseSnapshot() => Interlocked.Decrement(ref _snapshots);
}

internal delegate long EntryStep<T>(in T entry) where T : struct;

internal sealed partial class BlockLog<T>
{
    /// <summary>Main thread: the first <paramref name="count"/> entries (fewer if the log holds fewer), sharing the blocks.</summary>
    public (T[][] Blocks, int BlockCount, int Count) Snapshot(int count)
    {
        int available = Volatile.Read(ref _count);
        T[][] table = Volatile.Read(ref _blocks);
        int kept = Math.Clamp(count, 0, available);
        int blocks = (kept + blockLength - 1) / blockLength;
        T[][] copy = new T[blocks][];
        Array.Copy(table, copy, blocks);
        return (copy, blocks, kept);
    }

    /// <summary>Main thread: the entries of the steps up to <paramref name="step"/> (the log is in step order).</summary>
    public (T[][] Blocks, int BlockCount, int Count) Snapshot(long step, EntryStep<T> stepOf)
    {
        (T[][] blocks, int blockCount, int count) = Snapshot(int.MaxValue);
        while (count > 0 && (blocks[(count - 1) / blockLength] is null || stepOf(in blocks[(count - 1) / blockLength][(count - 1) % blockLength]) > step)) count--;
        return (blocks, blockCount, count);
    }
}
