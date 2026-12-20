using System.Numerics;
using RacingGame.Session.Race;

namespace RacingGame.Session;

/// <summary>The opponents of the session: every operation goes to its <see cref="CarWorld"/>.</summary>
public sealed partial class PhysicsSession
{
    public int OpponentCount => _world.Count;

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

    private void ResolveCarContacts() =>
        CarContactCount += CarContactSolver.Resolve(_bodies, _boundCenters, _boundRadii, _world.Count + 1);

    private OpponentStates CollectOpponents()
    {
        OpponentStates states = default;
        if (_world.Count > 0) _world.FillStates(states);
        return states;
    }

    /// <summary>Stops and joins the workers; the session stays usable in series. Call once the simulation loop has stopped.</summary>
    public void Dispose() => _world.Dispose();
}
