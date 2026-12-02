namespace RacingGame.Session;

/// <summary>Opponent workers of plan 35 (contrat-travailleurs.md). Skeleton: the worker count is stored, the step stays serial.</summary>
public sealed partial class PhysicsSession
{
    private int _opponentWorkers;
    private long _parallelOpponentSteps, _serialOpponentSteps;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/>, never during a batch.</summary>
    public void ConfigureOpponentWorkers(int workers) => _opponentWorkers = Math.Max(0, workers);

    /// <summary>Opponent steps done in parallel since construction.</summary>
    public long ParallelOpponentSteps => _parallelOpponentSteps;

    /// <summary>Opponent steps done serially since construction.</summary>
    public long SerialOpponentSteps => _serialOpponentSteps;
}
