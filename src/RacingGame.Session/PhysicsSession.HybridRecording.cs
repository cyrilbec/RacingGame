using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Session;

/// <summary>Hooks of the hybrid replay recorder: states of the player at the interval and of the other cars as their motion asks, waiting contact of the player, cells written by the track effects. Nothing runs without a recorder.</summary>
public sealed partial class PhysicsSession
{
    private HybridReplayRecorder? _hybrid;
    private HybridEffectsObserver? _hybridObserver;
    private PendingContactState _lastPendingRecorded;
    private AeroWake _lastWakeRecorded = AeroWake.CleanAir;
    private VehicleSimulator? _playerSimulator;

    /// <summary>The recorder of the race against other cars; set before the loop runs. Without one the session pays nothing and its bits do not change.</summary>
    public HybridReplayRecorder? HybridRecorder
    {
        get => _hybrid;
        set { _hybrid = value; ApplyHybridRecorder(); }
    }

    /// <summary>Geometry of the car of the player, for the participants of a hybrid replay.</summary>
    public CarDescription? PlayerDescription => (solver as VehicleSimulator)?.Describe();

    /// <summary>
    /// Where the player may touch the track: lets the recording keep only the effects of the others that the replay needs. Only the rubber is limited
    /// to the neighbourhood of the player: the water flows from cell to cell at every step, so a cell written far away still reaches the cells under
    /// the wheels (a difference of one ulp, then the state of the player drifts); all the writes of the others on the water are kept.
    /// </summary>
    public HybridTrackFootprint TrackFootprint => new(_trackRubber?.Grid.Layout, null);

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

    private long _hybridFlushedTick = -1;

    /// <summary>
    /// Closes the states of the attempt that ends: records the cars at the current step if it is not a sampling step, so that the replay ends on the last pose
    /// of the race instead of extrapolating it. Called at a reset and by the host when it stops; once per step.
    /// </summary>
    public void FlushHybridRecording()
    {
        if (_hybrid is not { } recorder || _tick <= 0 || _tick == _hybridFlushedTick) return;
        _hybridFlushedTick = _tick;
        if (_tick % recorder.StateIntervalSteps != 0) RecordHybridStates(_tick);
        RecordHybridCars(_tick, close: true);
    }

    private void ResetHybridRecording(long attempt)
    {
        _hybridFlushedTick = -1;
        _lastPendingRecorded = default;
        _lastWakeRecorded = AeroWake.CleanAir;
        if (_hybrid is not null) ResetHybridCars();
        _hybrid?.Reset(attempt);
    }

    // At the end of a step: the waiting contact of the player and the wake it was in, if they changed, its state if the step is at the interval, then the cars.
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
        if (_wakes.Length > 0 && _wakes[0] != _lastWakeRecorded)
        {
            _lastWakeRecorded = _wakes[0];
            recorder.PlayerWakeRecorded(step, in _lastWakeRecorded);
        }
        if (step % recorder.StateIntervalSteps == 0) RecordHybridStates(step);
        else RecordHybridCars(step, close: false);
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
        RecordHybridCars(step, close: false);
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
