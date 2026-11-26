using Godot;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Client;

/// <summary>Connects the simulation worker to the Godot node lifecycle and log.</summary>
public partial class PhysicsRunner : Node
{
    private RealtimePhysicsLoop? _loop;

    public long RequestedAttempt => _loop!.RequestedAttempt;
    public bool IsRunning => _loop!.IsRunning;
    internal RealtimePhysicsLoop Loop => _loop!;

    public void Configure(PhysicsSession session, VehicleSpawn spawn)
    {
        if (_loop is not null)
            throw new InvalidOperationException("Configure the physics runner once, before starting its worker.");
        _loop = new RealtimePhysicsLoop(session, spawn, Gameplay.SimulationConfiguration.LoadLoopOptions());
    }

    public override void _Ready() =>
        (_loop ?? throw new InvalidOperationException("Configure the physics runner before adding it to the scene.")).Start();

    public void QueueReset() => _loop!.QueueReset();

    public bool TryReadLatest(out PublishedStep snapshot)
    {
        ReportFailure();
        return _loop!.TryReadLatest(out snapshot);
    }

    public override void _ExitTree()
    {
        if (_loop?.Stop(TimeSpan.FromSeconds(2)) == false)
            GD.PushError("The vehicle simulation did not stop within two seconds.");
        ReportFailure();
    }

    private void ReportFailure()
    {
        if (_loop?.TakeFailure() is { } failure)
            GD.PushError($"Vehicle simulation stopped: {failure}");
    }
}
