using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>Hooks of the hybrid replay recorder: states at the interval, waiting contact of the player, cells written by the track effects. Nothing runs without a recorder.</summary>
public sealed partial class PhysicsSession
{
    private HybridReplayRecorder? _hybrid;
    private HybridEffectsObserver? _hybridObserver;
    private PendingContactState _lastPendingRecorded;
    private VehicleSimulator? _playerSimulator;

    /// <summary>The recorder of the race against other cars; set before the loop runs. Without one the session pays nothing and its bits do not change.</summary>
    public HybridReplayRecorder? HybridRecorder
    {
        get => _hybrid;
        set { _hybrid = value; ApplyHybridRecorder(); }
    }

    /// <summary>Geometry of the car of the player, for the participants of a hybrid replay.</summary>
    public CarDescription? PlayerDescription => (solver as VehicleSimulator)?.Describe();

    /// <summary>Where the player may touch the track (grids of the rubber and of the water): lets the recording keep only the effects of the others that the replay needs.</summary>
    public HybridTrackFootprint TrackFootprint => new(_trackRubber?.Grid.Layout, _trackWater?.Layout);

    private void ApplyHybridRecorder()
    {
        _playerSimulator = solver as VehicleSimulator;
        if (_remote is { } remote) remote.Hybrid = _hybrid;
        if (_effects is { } effects)
        {
            _hybridObserver = _hybrid is null ? null : new HybridEffectsObserver(this);
            effects.Observer = _hybridObserver;
        }
    }

    private void ResetHybridRecording(long attempt)
    {
        _lastPendingRecorded = default;
        _hybrid?.Reset(attempt);
    }

    // At the end of a step: the waiting contact of the player if it changed, then the states if the step is at the interval.
    private void RecordHybridStep(long step)
    {
        HybridReplayRecorder recorder = _hybrid!;
        if (_playerSimulator is { } simulator)
        {
            PendingContactState pending = simulator.ReadPendingContact();
            if (pending != _lastPendingRecorded)
            {
                recorder.PlayerCarContactRecorded(step, in pending);
                _lastPendingRecorded = pending;
            }
        }
        if (step % recorder.StateIntervalSteps == 0) RecordHybridStates(step);
    }

    private void RecordHybridStates(long step)
    {
        HybridReplayRecorder recorder = _hybrid!;
        float station = float.NaN;
        if (course is { } stageCourse)
        {
            System.Numerics.Vector3 position = _playerStep.State.PositionMeters;
            station = stageCourse.Road.Project(new System.Numerics.Vector2(position.X, position.Y)).Station;
        }
        recorder.RecordState(step, 0, OpponentState.From(in _playerStep), _playerStep.State.AngularVelocityRadPerSec, station);
        if (_remote is not { } remote) return;
        for (int i = 0; i < remote.Count; i++)
            if (remote.IsPresent(i)) recorder.RecordState(step, (byte)(i + 1), remote.StateOf(i), remote.AngularVelocityOf(i));
    }

    private sealed class HybridEffectsObserver(PhysicsSession session) : Race.ITrackEffectsObserver
    {
        public void OnApplied(long step, ReadOnlySpan<int> rubberCells, ReadOnlySpan<int> waterCells)
        {
            if (session._hybrid is not { } recorder) return;
            recorder.BeginEffects(step);
            if (session._trackRubber is { } rubber)
                for (int i = 0; i < rubberCells.Length; i++) recorder.AddRubberCell(rubberCells[i], rubber.ReadCell(rubberCells[i]));
            if (session._trackWater is { } water)
                for (int i = 0; i < waterCells.Length; i++) recorder.AddWaterCell(waterCells[i], water.ReadCell(waterCells[i]));
            recorder.EndEffects();
        }
    }
}
