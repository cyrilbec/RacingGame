using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.AI;

/// <summary>
/// Cadence of an opponent car (<c>OpponentScheduler</c>) for a lone simulated run: the session ticks at the player rate, the solver
/// and the driver advance only at <c>min(OpponentHz, playerHz)</c> through the same integer accumulator, with the exact elapsed step.
/// The source and the solver share one instance; the session calls the source first, then the solver, at every tick.
/// </summary>
internal sealed class OpponentCadence
{
    private readonly int _playerHz, _opponentHz;
    private int _accumulator, _ticksSinceStep, _ticks;

    public OpponentCadence(int playerHz)
    {
        _playerHz = playerHz;
        _opponentHz = Math.Min(PhysicsModelRevision.OpponentHz, playerHz);
        Reset();
    }

    public void Reset() { _accumulator = 0; _ticksSinceStep = 0; _ticks = 0; }

    /// <summary>Counts a session tick; true when the car advances at this tick, with the ticks elapsed since its last step.</summary>
    public bool Tick(out int ticks)
    {
        _ticksSinceStep++;
        _accumulator += _opponentHz;
        if (_accumulator < _playerHz) { _ticks = 0; ticks = 0; return false; }
        _accumulator -= _playerHz;
        ticks = _ticks = _ticksSinceStep;
        _ticksSinceStep = 0;
        return true;
    }

    /// <summary>Ticks elapsed for the step of the current tick (0: the solver holds its last frame).</summary>
    public int CurrentTicks => _ticks;
}

/// <summary>Driver that is asked for a command only when the car advances; between two steps it holds the last one.</summary>
internal sealed class OpponentCadenceSource(IDriverCommandSource inner, OpponentCadence cadence) : IDriverCommandSource
{
    private DriverInputs _last;

    public bool UsesTarmacAssist => inner.UsesTarmacAssist;
    public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;
    public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;

    public void BindTrackState(TrackWaterState? water) => inner.BindTrackState(water);

    public bool UsesRaceView => inner.UsesRaceView;

    public void BindRaceView(RaceView? view, int participantId) => inner.BindRaceView(view, participantId);

    public void Reset() { cadence.Reset(); _last = default; inner.Reset(); }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (cadence.Tick(out int ticks))
            _last = inner.GetCommand(step with { DeltaSeconds = ticks * step.DeltaSeconds }, in observation);
        return _last;
    }
}

/// <summary>Solver that advances by the ticks elapsed since its last step and holds its frame in between. It offers the light step to the session (<see cref="IVehicleStepSource"/>):
/// the frame is read on demand, once per solver step (<c>presentation</c>), or reduced to the state, the force feedback and the gear change (the step result carries them) when
/// nobody reads the presentation, which saves the heavy snapshot of the solver.</summary>
internal sealed class OpponentCadenceSolver(VehicleSimulator inner, OpponentCadence cadence, bool presentation = true) : IVehicleSimulation, IVehicleStepSource, IPhysicsTelemetrySource, ITireAmbientReceiver, IWindReceiver
{
    private VehicleFrame _frame;
    private VehicleStepResult _step;
    private bool _stale;

    public VehicleFrame Reset(in VehicleSpawn spawn)
    {
        cadence.Reset();
        _frame = inner.Reset(in spawn);
        _step = VehicleStepResult.From(in _frame);
        _stale = false;
        return _frame;
    }

    public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
    {
        int ticks = cadence.CurrentTicks;
        if (ticks > 0)
        {
            _frame = inner.Step(ticks * fixedDeltaSeconds, in command);
            _step = VehicleStepResult.From(in _frame);
            _stale = false;
        }
        return _frame;
    }

    public VehicleStepResult Advance(float fixedDeltaSeconds, in DriverInputs command)
    {
        int ticks = cadence.CurrentTicks;
        if (ticks > 0)
        {
            _step = inner.Advance(ticks * fixedDeltaSeconds, in command);
            _stale = true;
        }
        return _step;
    }

    public VehicleFrame ReadFrame()
    {
        if (!_stale) return _frame;
        _frame = presentation ? inner.ReadFrame() : new VehicleFrame(_step.State) { ForceFeedback = _step.ForceFeedback, GearChange = _step.GearChange };
        _stale = false;
        return _frame;
    }

    public void ReadFootprint(out WheelFootprint footprint) => inner.ReadFootprint(out footprint);

    public bool TryReadTelemetry(out PhysicsTelemetry telemetry) => ((IPhysicsTelemetrySource)inner).TryReadTelemetry(out telemetry);

    public void SetTireAmbient(float airC, float roadC) => inner.SetTireAmbient(airC, roadC);
    public void SetTireSubRatePhase(int gridIndex, int playerHz) => inner.SetTireSubRatePhase(gridIndex, playerHz);
    public void SetWind(Vector3 velocityMps) => inner.SetWind(velocityMps);
}
