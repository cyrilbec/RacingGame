using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>
/// Les <see cref="StepCount"/> premières commandes d'un essai, lisibles depuis un autre thread pendant que l'enregistreur continue. Tant que
/// l'instantané n'est pas libéré (<see cref="Dispose"/>), l'enregistreur ne réutilise aucun bloc.
/// </summary>
public sealed class ReplaySnapshot : IDisposable
{
    private ReplayRecorder? _owner;
    private readonly DriverInputs[][] _blocks;
    private readonly RubberGrid? _rubberStart;

    internal ReplaySnapshot(ReplayRecorder owner, DriverInputs[][] blocks, int count, RubberGrid? rubberStart)
    {
        _owner = owner;
        _blocks = blocks;
        StepCount = count;
        _rubberStart = rubberStart;
    }

    public int StepCount { get; }

    /// <summary>Fige l'instantané en un replay (mêmes arguments que <see cref="ReplayRecorder.ToFile(ReplayHeader, in VehicleSpawn, RubberGrid?, float)"/>).</summary>
    public ReplayFile ToFile(ReplayHeader header, in VehicleSpawn spawn, float rubberLevel = 0f) =>
        new(header, spawn, ReplayRecorder.Flatten(_blocks, StepCount), _rubberStart, rubberLevel);

    public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ReleaseSnapshot();
}

public sealed partial class ReplayRecorder
{
    private int _snapshots;

    /// <summary>
    /// Thread principal : instantané des <paramref name="count"/> premières commandes de l'essai <paramref name="attempt"/> en cours. Ces pas
    /// doivent avoir été publiés (la publication rend leurs commandes visibles). Null si l'essai n'est plus en cours ou s'il lui manque des pas.
    /// </summary>
    public ReplaySnapshot? TrySnapshot(long attempt, int count)
    {
        DriverInputs[][] table = Volatile.Read(ref _blocks);
        if (count <= 0 || _attempt != attempt || Volatile.Read(ref _count) < count) return null;
        Interlocked.Increment(ref _snapshots);
        ReplaySnapshot snapshot = Capture(table, count, _rubberStart);
        // Un reset survenu pendant la copie a changé de tableau : l'essai sera remis par TryTakeCompleted.
        if (Volatile.Read(ref _blocks) == table && _attempt == attempt && table[(count - 1) / BlockLength] is not null) return snapshot;
        snapshot.Dispose();
        return null;
    }

    /// <summary>Thread principal : instantané d'un essai fini, avant de le rendre par <see cref="Return"/>.</summary>
    public ReplaySnapshot Snapshot(in RecordedAttempt attempt)
    {
        Interlocked.Increment(ref _snapshots);
        return Capture(attempt.Blocks, attempt.Count, attempt.RubberStart);
    }

    private ReplaySnapshot Capture(DriverInputs[][] table, int count, RubberGrid? rubberStart)
    {
        DriverInputs[][] blocks = new DriverInputs[(count + BlockLength - 1) / BlockLength][];
        Array.Copy(table, blocks, blocks.Length);
        return new ReplaySnapshot(this, blocks, count, rubberStart);
    }

    internal void ReleaseSnapshot() => Interlocked.Decrement(ref _snapshots);
}
