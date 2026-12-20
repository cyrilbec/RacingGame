using System.Numerics;
using RacingGame.Session.Race;

namespace RacingGame.Session;

/// <summary>The opponents of the session: every operation goes to its <see cref="CarWorld"/>.</summary>
public sealed partial class PhysicsSession
{
    public int OpponentCount => _world.Count;

    /// <summary>Number of opponents published to the client: the ones received through the connection.</summary>
    internal int PublishedOpponentCount => _remote?.Count ?? 0;

    /// <summary>Opponent steps done in parallel since construction.</summary>
    public long ParallelOpponentSteps => _world.ParallelOpponentSteps;

    /// <summary>Opponent steps done serially since construction.</summary>
    public long SerialOpponentSteps => _world.SerialOpponentSteps;

    /// <summary>Planification des adversaires du mode nouveau, null sans eux (contrôles).</summary>
    internal OpponentScheduler? Scheduler => _world.Scheduler;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/> (which creates the threads), never during a batch.</summary>
    public void ConfigureOpponentWorkers(int workers) => _world.ConfigureWorkers(workers);

    /// <summary>Default composition: half the logical processors minus two, at most 6; none below 4 opponents.</summary>
    public static int DefaultOpponentWorkers(int opponents) => CarWorld.DefaultWorkers(opponents);

    // Stale messages of the previous attempt are consumed first; the server then publishes the cars at their spawn (delivered at step 0).
    private void ResetCars(long attempt)
    {
        if (_localServer is not ILocalCarServer server) { _world.Reset(attempt); return; }
        _connection!.Drain(long.MaxValue, _remote!);
        server.Reset(attempt);
        _connection.Drain(0, _remote!);
    }

    // After a restored snapshot the states in flight are stale: the server publishes the restored cars again.
    private void RepublishCars()
    {
        if (_localServer is not ILocalCarServer server) return;
        _connection!.Drain(long.MaxValue, _remote!);
        server.Republish();
        _connection.Drain(0, _remote!);
    }

    private OpponentStates CollectOpponents()
    {
        OpponentStates states = default;
        if (_remote is { Count: > 0 } remote) remote.Fill(states);
        return states;
    }

    /// <summary>Stops and joins the workers; the session stays usable in series. Call once the simulation loop has stopped.</summary>
    public void Dispose()
    {
        _world.Dispose();
        (_localServer as IDisposable)?.Dispose();
    }
}
