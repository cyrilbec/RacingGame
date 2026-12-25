using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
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

    /// <summary>Allocation checks: managed bytes of the opponent worker threads and clusters they ran (see <see cref="Race.CarWorld"/>).</summary>
    internal long OpponentWorkerAllocatedBytes => _world.WorkerAllocatedBytes;

    internal long OpponentWorkerClusters => _world.WorkerClusters;

    /// <summary>Planification des adversaires du mode nouveau, null sans eux (contrôles).</summary>
    internal OpponentScheduler? Scheduler => _world.Scheduler;

    /// <summary>0 keeps the serial path. Call before the first <see cref="Reset"/> (which creates the threads), never during a batch.</summary>
    public void ConfigureOpponentWorkers(int workers) => _world.ConfigureWorkers(workers);

    /// <summary>Default composition: half the logical processors minus two, at most 6; none below 4 opponents.</summary>
    public static int DefaultOpponentWorkers(int opponents) => CarWorld.DefaultWorkers(opponents);

    private TrackEffectsApplier? _effects;
    private RaceStatusTracker? _raceStatus;

    private RaceStatus CurrentRace => _raceStatus is { } tracker ? tracker.Status : default;

    /// <summary>The track effects of the other cars, delivered by the server: counters, and the observer of the cells they wrote. Null until <see cref="ConfigureRace"/>.</summary>
    public TrackEffectsApplier? TrackEffects => _effects;

    // The water and the rubber of the stage reach the world of the cars and the applier of the track effects.
    private void ConfigureTrackStates()
    {
        // Network mode: the world the session shares with a local server is the server's, on the server's own track.
        if (!_networkTrack) _world.ConfigureTrack(_trackWater, _trackRubber);
        _effects?.Configure(_trackWater, _trackRubber);
        ConfigureTrackSync();
    }

    // Network mode: the player's wheel effects are journaled, replayed on the session's track and sent to the server.
    private void ConfigureTrackSync()
    {
        if (_networkTrack && (_trackWater is not null || _trackRubber is not null) && _connection is { } connection)
        {
            (_trackSync ??= new SessionTrackSync(connection.Local, Rate.FrequencyHz)).Configure(_trackWater, _trackRubber);
            if (_effects is not null) _effects.Sync = _trackSync;
        }
    }

    // Network mode: the track of the session is its own, kept in line with the server's by the journals and the cells that count.
    private bool _networkTrack;
    private SessionTrackSync? _trackSync;

    /// <summary>Journals de piste du joueur envoyés au serveur : messages et octets de charge utile depuis la composition (mode réseau).</summary>
    internal long TrackJournalMessages => _trackSync?.Messages ?? 0;
    internal long TrackJournalBytes => _trackSync?.Bytes ?? 0;
    internal long TrackJournalOverflow => _trackSync?.Overflow ?? 0;

    private void ConfigureTrackEffects(ILocalRaceServer? localServer)
    {
        _effects = new TrackEffectsApplier { Server = localServer as ILocalCarServer };
        if (_networkTrack) _effects.EnableNetwork(_connection!.Local);
        _remote!.Effects = _effects;
        _raceStatus = new RaceStatusTracker { PoolSource = () => (localServer as ILocalCarServer)?.Standings };
        _remote.Race = _raceStatus;
        _effects.Configure(_trackWater, _trackRubber);
        ConfigureTrackSync();
        ApplyHybridRecorder();
    }

    // The effects still in flight belong to the attempt or to the state being left: they are given back unapplied.
    private void DiscardInFlight()
    {
        if (_effects is { } effects) effects.Discard = true;
        if (_raceStatus is { } status) status.Discard = true;
        _connection!.Drain(long.MaxValue, _remote!);
        if (_effects is { } after) after.Discard = false;
        if (_raceStatus is { } statusAfter) statusAfter.Discard = false;
    }

    // Stale messages of the previous attempt are consumed first; the server then publishes the cars at their spawn (delivered at step 0).
    private void ResetCars(long attempt)
    {
        if (_hybridReplay is not null) { ResetHybridReplayCars(); return; }
        _trackSync?.Reset();
        if (_localServer is null && _connection is { } remoteConnection)
        {
            // Remote server: the car introduces itself, then reads what the server already published.
            _raceStatus?.Reset();
            CarDescription own = solver is RacingGame.Physics.VehicleSimulator simulator ? simulator.Describe() : default;
            remoteConnection.Post(new CarDescriptionMessage(new MessageHeader(remoteConnection.Local, ParticipantId.Server, 0, 0, 0), remoteConnection.Local, own));
            remoteConnection.Drain(0, _remote!);
            return;
        }
        if (_localServer is not ILocalCarServer server) { _world.Reset(attempt); return; }
        DiscardInFlight();
        _raceStatus?.Reset();
        server.Reset(attempt);
        _connection!.Drain(0, _remote!);
    }

    // After a restored snapshot the states in flight are stale: the server publishes the restored cars again.
    private void RepublishCars()
    {
        if (_localServer is not ILocalCarServer server) return;
        server.WaitIdle();
        DiscardInFlight();
        // The server dropped the impulses it had not received: the ghosts must not keep predicting them.
        _remote!.ClearInFlight();
        server.Republish();
        _connection!.Drain(0, _remote!);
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
        _rollback?.Dispose();
        (_localServer as IDisposable)?.Dispose();
    }
}
