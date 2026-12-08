using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

public enum SimulationAudioEventKind : byte { GearShift, Backfire, Impact, WheelImpact }
public enum ImpactCause : byte { Body, Ground, BumpStop, Landing, KerbStrike }
/// <param name="Zone">Zone of the body hit (Body, Ground); Floor for a wheel.</param>
/// <param name="Wheel">0 FL, 1 FR, 2 RL, 3 RR; 255 for the body.</param>
/// <param name="ContactPointMeters">World, ISO 8855 (x forward, y left, z up); the wheel position for a wheel impact.</param>
/// <param name="DeltaVMps">Body: |sum of impulses| / mass; wheel: suspension speed at the trigger.</param>
public readonly record struct ImpactDetail(DamageZone Zone, byte Wheel, ImpactCause Cause, System.Numerics.Vector3 ContactPointMeters, float DeltaVMps);
public readonly record struct SimulationAudioEvent(long Attempt, long Tick, SimulationAudioEventKind Kind, float Strength)
{
    public ImpactDetail Detail { get; init; }
}
public readonly record struct ChassisScrapeState(bool Active, float SlideSpeedMps, float NormalForceNewtons,
    DamageZone Zone, System.Numerics.Vector3 ContactPointMeters);

/// <summary>Single producer (physics thread), single consumer (render thread), bounded newest-drop event pipe.</summary>
public sealed class SimulationAudioEventQueue
{
    private readonly SimulationAudioEvent[] _items;
    private long _write, _read, _dropped;
    public SimulationAudioEventQueue(int capacity = 256)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        _items = new SimulationAudioEvent[capacity];
    }
    public long DroppedCount => Interlocked.Read(ref _dropped);
    public bool TryWrite(in SimulationAudioEvent value)
    {
        long write = _write;
        if (write - Volatile.Read(ref _read) >= _items.Length) { Interlocked.Increment(ref _dropped); return false; }
        _items[(int)(write % _items.Length)] = value;
        Volatile.Write(ref _write, write + 1);
        return true;
    }
    public bool TryRead(out SimulationAudioEvent value)
    {
        long read = _read;
        if (read >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)(read % _items.Length)];
        Volatile.Write(ref _read, read + 1);
        return true;
    }
}

/// <summary>Advances a configured solver on the caller's simulation thread.</summary>
public sealed partial class PhysicsSession(
    IVehicleSimulation solver, IDriverCommandSource commands, StageCourse? course = null,
    ITrackQuery? assistTrack = null, SimulationRate rate = default) : ISimulationStateStore, IDisposable
{
    /// <summary>Fréquence par défaut (400 Hz). La fréquence effective est <see cref="Rate"/>.</summary>
    public const int ReferenceFrequencyHz = SimulationRate.ReferenceFrequencyHz;
    /// <summary>Pas par défaut, en secondes. Le pas effectif est <c>Rate.StepSeconds</c>.</summary>
    public const double ReferenceStepSeconds = 1d / ReferenceFrequencyHz;
    /// <summary>Pas par défaut, en flottant. Le pas effectif est <c>Rate.StepDeltaSeconds</c>.</summary>
    public const float ReferenceStepDeltaSeconds = (float)ReferenceStepSeconds;
    public SimulationRate Rate { get; } = rate.FrequencyHz == 0 ? new(SimulationRate.ReferenceFrequencyHz) : rate;
    /// <summary>Horloge des horodatages de couple (Stopwatch en jeu) ; la boucle temps réel y met la sienne, un contrôle une horloge virtuelle.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>Maximum number of opponent cars.</summary>
    public const int MaxOpponents = 31;

    // Opponents: arrays allocated by the first AddOpponent (composition), never per step.
    private IVehicleSimulation[] _opponentSolvers = [];
    private IDriverCommandSource[] _opponentSources = [];
    private VehicleSpawn[] _opponentSpawns = [];
    private VehicleStepResult[] _opponentResults = [];
    private IVehicleStepSource?[] _opponentStepSources = [];
    private int _opponentCount;
    // Light step: detected once; a solver without the interface goes through Step.
    private readonly IVehicleStepSource? _stepSource = solver as IVehicleStepSource;
    private VehicleStepResult _playerStep;
    // Contacts between cars: index 0 is the player, then the opponents; null for a solver without chassis spheres.
    private IChassisCollisionBody?[] _bodies = [];
    private Vector3[] _boundCenters = [];
    private float[] _boundRadii = [];

    public int OpponentCount => _opponentCount;

    /// <summary>Number of car pairs in closing contact resolved since the last <see cref="Reset"/>.</summary>
    public long CarContactCount { get; private set; }

    /// <summary>
    /// Adds an opponent car stepped after the player at every physics step, in the order of addition. Its solver must share the track
    /// of the player with <c>AdvancesTrackState = false</c>. Call before the loop runs; <see cref="Reset"/> puts it at <paramref name="spawn"/>.
    /// </summary>
    public void AddOpponent(IVehicleSimulation opponentSolver, IDriverCommandSource source, in VehicleSpawn spawn)
    {
        ArgumentNullException.ThrowIfNull(opponentSolver);
        ArgumentNullException.ThrowIfNull(source);
        if (_opponentCount >= MaxOpponents) throw new InvalidOperationException($"At most {MaxOpponents} opponents.");
        if (_opponentSolvers.Length == 0)
        {
            _opponentSolvers = new IVehicleSimulation[MaxOpponents];
            _opponentSources = new IDriverCommandSource[MaxOpponents];
            _opponentSpawns = new VehicleSpawn[MaxOpponents];
            _opponentResults = new VehicleStepResult[MaxOpponents];
            _opponentStepSources = new IVehicleStepSource?[MaxOpponents];
            AllocateOpponentBuffers();
            _bodies = new IChassisCollisionBody?[MaxOpponents + 1];
            _boundCenters = new Vector3[MaxOpponents + 1];
            _boundRadii = new float[MaxOpponents + 1];
            _bodies[0] = solver as IChassisCollisionBody;
        }
        _bodies[_opponentCount + 1] = opponentSolver as IChassisCollisionBody;
        _opponentSolvers[_opponentCount] = opponentSolver;
        _opponentStepSources[_opponentCount] = opponentSolver as IVehicleStepSource;
        _opponentSources[_opponentCount] = source;
        _opponentSpawns[_opponentCount] = spawn;
        _opponentCount++;
    }

    // Snapshot. Order: player solver, opponent solvers by index, water, rubber, timing. A part that is
    // absent or does not implement the contract writes nothing. Not saved: the session counters (_tick, _lastGear...), the
    // published queues, which belong to the run, not to the simulated world, and the state of the opponents' command sources.
    private TrackWaterState? _trackWater;

    /// <summary>Registers the water of the stage (stepped by the solver) so that the session snapshot covers it.</summary>
    public void ConfigureTrackWater(TrackWaterState water) { _trackWater = water; RefreshClusterGeometry(); }

    private RacingGame.Physics.Weather.WindModel? _wind;

    /// <summary>Applies the wind of the model to the player and the opponents before each step, on the simulated clock of the published sky.</summary>
    public void ConfigureWind(RacingGame.Physics.Weather.WindModel wind) => _wind = wind ?? throw new ArgumentNullException(nameof(wind));

    private void ApplyWind(long tick)
    {
        if (_wind is not { } wind) return;
        System.Numerics.Vector3 velocity = wind.Evaluate(tick / (double)Rate.FrequencyHz).VelocityMps;
        if (solver is IWindReceiver player) player.SetWind(velocity);
        for (int i = 0; i < _opponentCount; i++)
            if (_opponentSolvers[i] is IWindReceiver opponent) opponent.SetWind(velocity);
    }

    private int StoreCount => 4 + _opponentCount;

    private ISimulationStateStore? StoreAt(int index)
    {
        if (index == 0) return solver as ISimulationStateStore;
        index--;
        if (index < _opponentCount) return _opponentSolvers[index] as ISimulationStateStore;
        return (index - _opponentCount) switch { 0 => _trackWater, 1 => _trackRubber, _ => _stage };
    }

    public int StateSizeBytes
    {
        get
        {
            int size = 0;
            for (int i = 0; i < StoreCount; i++) if (StoreAt(i) is { } store) size += store.StateSizeBytes;
            return size;
        }
    }

    public void SaveState(Span<byte> destination)
    {
        int offset = 0;
        for (int i = 0; i < StoreCount; i++)
        {
            if (StoreAt(i) is not { } store) continue;
            store.SaveState(destination[offset..]);
            offset += store.StateSizeBytes;
        }
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        int offset = 0;
        for (int i = 0; i < StoreCount; i++)
        {
            if (StoreAt(i) is not { } store) continue;
            store.LoadState(source[offset..]);
            offset += store.StateSizeBytes;
        }
        _footprintsStale = true;
    }

    private readonly StageTiming? _stage = course is { } value ? new StageTiming(value) : null;
    private readonly TripleBuffer<SteeringTorqueSample> _steering = new(default);
    private readonly SteeringBatchQueue _steeringBatches = new();
    private VehicleFrame _vehicle;
    private long _tick;
    private int _lastGear;
    private bool _lastBackfire;
    private readonly ChassisImpactDetector _impactDetector = new();
    private readonly SimulationAudioEventQueue _audioEvents = new();
    private WheelImpactDetector? _wheelImpactDetector;
    private readonly CabinVibrationQueue _cabinVibration = new(
        CabinVibrationQueue.CapacityFor(rate.FrequencyHz == 0 ? SimulationRate.ReferenceFrequencyHz : rate.FrequencyHz),
        rate.FrequencyHz == 0 ? SimulationRate.ReferenceFrequencyHz : rate.FrequencyHz);
    private CabinVibrationFilter? _cabinFilter;
    private readonly SkidMarkQueue _skidMarks = new();
    private SkidMarkEmitter? _skidEmitter;
    private WiperSystem? _wipers;
    private WiperAudioQueue? _wiperAudio;
    private System.Numerics.Vector3 _wiperPreviousVelocity, _wiperForce = new(0f, 0f, 9.80665f);
    private bool _wiperHasPreviousVelocity;
    private RacingGame.Physics.Presentation.HoodMountDynamics? _hoodMount;
    private System.Numerics.Vector3 _hoodMountFromReference;

    public long Attempt { get; private set; }
    private TrackRubberState? _trackRubber;
    private RubberGrid? _replayRubber;
    public RubberGrid? AttemptRubber { get; private set; }
    public void ConfigureTrackRubber(TrackRubberState rubber, RubberGrid? replayStart = null)
    { _trackRubber = rubber; _replayRubber = replayStart?.Clone(); RefreshClusterGeometry(); }
    public SimulationAudioEventQueue AudioEvents => _audioEvents;

    /// <summary>Enables wheel impact events (bump stop, landing, kerb) from the suspension travel of each wheel (FL, FR, RL, RR). Call before the loop runs.</summary>
    public void ConfigureWheelImpacts(ReadOnlySpan<float> travelMeters, ReadOnlySpan<float> bumpStopEngagementMeters) =>
        _wheelImpactDetector = new WheelImpactDetector(travelMeters, bumpStopEngagementMeters);
    /// <summary>High-passed wheel suspension forces, one sample per physics step; empty until <see cref="ConfigureCabinVibration"/>.</summary>
    public CabinVibrationQueue CabinVibration => _cabinVibration;
    public SkidMarkQueue SkidMarks => _skidMarks;

    /// <summary>Enables skid mark emission at each physics step. Configure before starting the loop.</summary>
    public void ConfigureSkidMarks(SkidMarkSettings settings) => _skidEmitter = new(settings, _skidMarks, assistTrack);

    /// <summary>
    /// Starts feeding <see cref="CabinVibration"/> at every physics step (sub-steps of a batch included), filtered by a
    /// second-order high-pass at <paramref name="highPassHz"/>. Call before the loop runs; a session never configured
    /// writes nothing.
    /// </summary>
    public void ConfigureCabinVibration(float highPassHz = CabinVibrationFilter.DefaultHighPassHz) =>
        _cabinFilter = new CabinVibrationFilter(Rate.FrequencyHz, highPassHz);

    /// <summary>Wiper excitation (motor and friction of each blade), one sample per physics step; null until <see cref="ConfigureWipers"/> asks for the audio.</summary>
    public WiperAudioQueue? WiperAudio => _wiperAudio;

    /// <summary>
    /// Runs the wiper system of the vehicle at every physics step (sub-steps of a batch included) and publishes its blades in
    /// <see cref="VehiclePresentation.Wipers"/>. The mode comes from the command, so a replay reproduces motion and sound. With
    /// <paramref name="audio"/>, also feeds <see cref="WiperAudio"/>. Call before the loop runs.
    /// </summary>
    public void ConfigureWipers(WiperSpecs specs, bool audio)
    {
        _wipers = new WiperSystem(specs);
        _wiperAudio = audio ? new WiperAudioQueue(WiperAudioQueue.CapacityFor(Rate.FrequencyHz), Rate.FrequencyHz) : null;
    }

    /// <summary>
    /// Remembers the hood camera support (presentation only, never read by the solver) and its mount point from the reference point,
    /// body frame. Advanced after the wipers at every physics step and published in <see cref="VehiclePresentation.HoodMount"/>.
    /// Call before the loop runs.
    /// </summary>
    public void ConfigureHoodMount(RacingGame.Physics.Presentation.HoodMountSettings settings, System.Numerics.Vector3 mountFromReferenceIso)
    {
        _hoodMount = new RacingGame.Physics.Presentation.HoodMountDynamics(settings);
        _hoodMountFromReference = mountFromReferenceIso;
    }

    /// <summary>Steering mechanics of the loaded vehicle for the force feedback processor; null when none was configured.</summary>
    public RacingGame.Physics.Contracts.SteeringSystemSpecs? SteeringSystem { get; private set; }

    /// <summary>Records the steering mechanics of the vehicle (<c>physics.steering.system</c>). Call before the loop runs.</summary>
    public void ConfigureSteeringSystem(RacingGame.Physics.Contracts.SteeringSystemSpecs specs) => SteeringSystem = specs;

    /// <summary>Reads the newest raw steering sample on the FFB worker only.</summary>
    public bool TryReadSteeringTorque(out SteeringTorqueSample sample) => _steering.TryRead(out sample);

    /// <summary>Queue of the steering samples of each batch, read by <see cref="TryReadSteeringTorqueMean"/>.</summary>
    public SteeringBatchQueue SteeringBatches => _steeringBatches;

    /// <summary>Reads, on the FFB worker only, the mean of the batches of <paramref name="attempt"/> published since the previous read.</summary>
    public bool TryReadSteeringTorqueMean(long attempt, out SteeringTorqueSample mean) =>
        _steeringBatches.TryReadMean(attempt, out mean);

    public PublishedStep Reset(in VehicleSpawn spawn, long? requestedAttempt = null)
    {
        long nextAttempt = requestedAttempt ?? checked(Attempt + 1);
        if (nextAttempt <= Attempt)
            throw new ArgumentOutOfRangeException(nameof(requestedAttempt), "Attempt must increase at each reset.");

        if (_trackRubber is { } rubber)
        {
            AttemptRubber = (_replayRubber ?? rubber.Grid).QuantizedCopy();
            rubber.Reset(AttemptRubber);
        }
        commands.Reset();
        _footprintsStale = true;
        EnsureWorkerThreads();
        _vehicle = solver.Reset(in spawn);
        _playerStep = VehicleStepResult.From(in _vehicle);
        for (int i = 0; i < _opponentCount; i++)
        {
            _opponentSources[i].Reset();
            VehicleFrame opponentFrame = _opponentSolvers[i].Reset(in _opponentSpawns[i]);
            _opponentResults[i] = VehicleStepResult.From(in opponentFrame);
        }
        Attempt = nextAttempt;
        CarContactCount = 0;
        _tick = 0;
        _lastGear = _vehicle.State.Gear;
        _lastBackfire = false;
        _cabinFilter?.Reset();
        _skidEmitter?.Reset();
        _impactDetector.Reset();
        _wheelImpactDetector?.Reset();
        if (_wipers is { } wipersAtReset)
        {
            wipersAtReset.Reset();
            _wiperHasPreviousVelocity = false;
            _wiperForce = new(0f, 0f, 9.80665f);
            _vehicle = _vehicle with { Presentation = _vehicle.Presentation with { Wipers = wipersAtReset.Presentation() } };
        }
        if (_hoodMount is { } hoodAtReset)
        {
            hoodAtReset.Reset();
            _vehicle = _vehicle with { Presentation = _vehicle.Presentation with { HoodMount = hoodAtReset.Presentation() } };
        }
        SteeringTorqueSample resetSample = new(Attempt, 0, Clock.GetTimestamp(), false, 0f);
        _steering.TryPublish(resetSample);
        _steeringBatches.Write(in resetSample);
        StageStatus stage = _stage?.Reset(new StageSample(_vehicle.State.PositionMeters, 0d)) ?? default;
        return new PublishedStep(Attempt, 0, 0d, _vehicle, stage)
        {
            Telemetry = ReadTelemetry(), Throttle01 = 0f,
            Opponents = _opponentCount == 0 ? default : CollectOpponents(), OpponentCount = (byte)_opponentCount
        };
    }

    private void ResolveCarContacts() =>
        CarContactCount += CarContactSolver.Resolve(_bodies, _boundCenters, _boundRadii, _opponentCount + 1);

    private OpponentStates CollectOpponents()
    {
        OpponentStates states = default;
        for (int i = 0; i < _opponentCount; i++) states[i] = OpponentState.From(in _opponentResults[i]);
        return states;
    }

    public PublishedStep Advance() => Advance(out _);

    internal PublishedStep Advance(out bool steeringPublished)
    {
        BeginBatch();
        try { return AdvanceCore(true, out steeringPublished); }
        finally { EndBatch(); }
    }

    /// <summary>
    /// Runs <see cref="SimulationRate.SubStepsPerBatch"/> fixed steps, then publishes one steering sample that is the mean
    /// of those steps (the decimation to the 1 kHz force feedback rate).
    /// </summary>
    public PublishedStep AdvanceBatch(out bool steeringPublished)
    {
        BeginBatch();
        try
        {
            int count = Rate.SubStepsPerBatch;
            if (count == 1) return AdvanceCore(true, out steeringPublished);
            _steeringSum = default;
            PublishedStep last = default;
            steeringPublished = false;
            for (int i = 0; i < count; i++)
                last = AdvanceCore(i == count - 1, out steeringPublished);
            return last;
        }
        finally { EndBatch(); }
    }

    private SteeringTorqueAccumulator _steeringSum;

    private PublishedStep AdvanceCore(bool publishSteering, out bool steeringPublished)
    {
        steeringPublished = false;
        if (Attempt == 0)
            throw new InvalidOperationException("Reset the session before its first step.");

        long nextTick = checked(_tick + 1);
        ApplyWind(nextTick);
        DriverStep step = new(nextTick, Rate.StepDeltaSeconds, Attempt);
        VehicleState state = _playerStep.State;
        DriverObservation observation = DriverObservation.FromState(
            state.PositionMeters, state.Orientation, state.LinearVelocityMps, state.EngineRpm,
            commands.UsesTarmacAssist ? assistTrack : null, _playerStep.GearChange, state.AngularVelocityRadPerSec.Z);
        DriverInputs command = commands.GetCommand(in step, in observation);
        float lockExcess = commands.SteeringLockExcessRadians;
        if (_stepSource is { } lightSource) _playerStep = lightSource.Advance(Rate.StepDeltaSeconds, in command);
        else
        {
            _vehicle = solver.Step(Rate.StepDeltaSeconds, in command);
            _playerStep = VehicleStepResult.From(in _vehicle);
        }
        _tick = nextTick;
        if (SimulationHealth.FirstNonFinite(in _playerStep) is { } nonFinite)
            throw new SimulationFaultException(nextTick, nonFinite);
        if (_opponentCount > 0) { AdvanceOpponents(nextTick); ResolveCarContacts(); }
        if (_wipers is { } wipers) AdvanceWipers(wipers, in command);
        if (_hoodMount is { } hoodMount)
            hoodMount.Step(Rate.StepDeltaSeconds, _hoodMountFromReference, _playerStep.State.Orientation,
                _playerStep.State.LinearVelocityMps, _playerStep.State.AngularVelocityRadPerSec);
        PhysicsTelemetry? telemetry = ReadTelemetry();
        if (_skidEmitter is { } skidEmitter)
        {
            if (telemetry is { } skidTelemetry) skidEmitter.Process(Attempt, in skidTelemetry);
            else skidEmitter.Reset();
        }
        if (_cabinFilter is { } cabin && telemetry is { } wheels)
        {
            CabinVibrationSample vibration = cabin.Process(Attempt, _tick, in wheels);
            _cabinVibration.TryWrite(in vibration);
        }
        if (_playerStep.State.Gear != _lastGear)
            _audioEvents.TryWrite(new SimulationAudioEvent(Attempt, _tick, SimulationAudioEventKind.GearShift, 1f));
        bool backfire = _playerStep.BackfireActive == true;
        if (backfire && !_lastBackfire)
            _audioEvents.TryWrite(new SimulationAudioEvent(Attempt, _tick, SimulationAudioEventKind.Backfire, 1f));
        if (telemetry is { } diagnostics)
        {
            Vector3 impulse = diagnostics.ChassisImpulseNewtonSeconds;
            VehicleState body = _playerStep.State;
            ChassisImpactInput impactInput = new(_tick / (double)Rate.FrequencyHz, Rate.StepDeltaSeconds, impulse,
                diagnostics.ChassisSoilContact, body.PositionMeters, body.Orientation, body.LinearVelocityMps,
                diagnostics.VehicleMassKg, _impactDetector.EmitsAt(_tick / (double)Rate.FrequencyHz) ? ReadPlayerFrame().Presentation.Damage : null);
            if (_impactDetector.Process(in impactInput, Attempt, _tick, out SimulationAudioEvent impactEvent))
                _audioEvents.TryWrite(in impactEvent);
            _wheelImpactDetector?.Process(_tick / (double)Rate.FrequencyHz, in diagnostics, Attempt, _tick, _audioEvents);
        }
        else { _impactDetector.Reset(); _wheelImpactDetector?.Reset(); }
        _lastGear = _playerStep.State.Gear;
        _lastBackfire = backfire;
        ForceFeedbackOutput torque = _playerStep.ForceFeedback.GetValueOrDefault();
        SteeringTorqueSample instant = SteeringTorqueSample.From(in torque, Attempt, _tick, 0,
            lockExcess, command.SteeringWheelAngleRad);
        if (Rate.SubStepsPerBatch > 1) _steeringSum.Add(in instant);
        if (publishSteering)
        {
            SteeringTorqueSample published = (Rate.SubStepsPerBatch > 1 ? _steeringSum.Mean(in instant) : instant)
                with { Timestamp = Clock.GetTimestamp() };
            steeringPublished = _steering.TryPublish(published);
            _steeringBatches.Write(in published);
        }

        double time = _tick / (double)Rate.FrequencyHz;
        _trackRubber?.PublishIfDue(time);
        StageStatus stage = _stage?.Advance(new StageSample(_playerStep.State.PositionMeters, time)) ?? default;
        if (!publishSteering) return default;
        VehicleFrame frame = ReadPlayerFrame();
        if (_wipers is { } publishedWipers)
            frame = frame with { Presentation = frame.Presentation with { Wipers = publishedWipers.Presentation() } };
        if (_hoodMount is { } publishedHood)
            frame = frame with { Presentation = frame.Presentation with { HoodMount = publishedHood.Presentation() } };
        return new PublishedStep(Attempt, _tick, time, frame, stage)
        {
            Telemetry = telemetry, Scrape = _impactDetector.Scrape, Throttle01 = Math.Clamp(command.Throttle, 0f, 1f),
            SteeringWheelAngleRad = float.IsFinite(command.SteeringWheelAngleRad) ? command.SteeringWheelAngleRad : 0f,
            Opponents = _opponentCount == 0 ? default : CollectOpponents(), OpponentCount = (byte)_opponentCount
        };
    }

    /// <summary>Frame of the player at the last step: the pure readout of the light step, else the frame <c>Step</c> returned.</summary>
    private VehicleFrame ReadPlayerFrame() => _stepSource?.ReadFrame() ?? _vehicle;

    private const float WiperForceCutoffHz = 25f;

    /// <summary>Energy, in joules, of an impact event that gives a force of 1 (about a 60 km/h frontal crash of a 1 250 kg car).</summary>
    public const float ImpactReferenceEnergyJ = 150_000f;

    /// <summary>
    /// Force [0, 1] of an impact sound: the event energy over <see cref="ImpactReferenceEnergyJ"/> when the damage is published
    /// and an event just absorbed energy, else the impulse over 120 N·s (the historical rule).
    /// </summary>
    public static float ImpactForce(float impulseNewtonSeconds, DamageState? damage)
    {
        if (damage is { } state)
        {
            float energy = 0f;
            for (int z = 0; z < DamageZoneValues.Length; z++) energy += state.LastEventEnergyJ[z];
            if (energy > 0f) return Math.Clamp(energy / ImpactReferenceEnergyJ, 0f, 1f);
        }
        return Math.Clamp(impulseNewtonSeconds / 120f, 0f, 1f);
    }

    private void AdvanceWipers(WiperSystem wipers, in DriverInputs command)
    {
        float dt = Rate.StepDeltaSeconds;
        VehicleState state = _playerStep.State;
        System.Numerics.Quaternion toBody = System.Numerics.Quaternion.Inverse(state.Orientation);
        System.Numerics.Vector3 velocity = state.LinearVelocityMps;
        System.Numerics.Vector3 air = -System.Numerics.Vector3.Transform(velocity, toBody);
        if (_wiperHasPreviousVelocity)
        {
            // Specific force = acceleration minus gravity, low-passed: contact jitter would otherwise shake the blades at the physics rate.
            System.Numerics.Vector3 world = (velocity - _wiperPreviousVelocity) / dt + new System.Numerics.Vector3(0f, 0f, 9.80665f);
            System.Numerics.Vector3 raw = System.Numerics.Vector3.Transform(world, toBody);
            float alpha = 1f - MathF.Exp(-MathF.Tau * WiperForceCutoffHz * dt);
            _wiperForce += (raw - _wiperForce) * alpha;
        }
        _wiperPreviousVelocity = velocity;
        _wiperHasPreviousVelocity = true;
        wipers.Step(dt, command.Wipers, command.WiperSweep, air, _wiperForce);
        if (_wiperAudio is { } queue)
        {
            WiperAudioSample sample = WiperAudioSample.From(Attempt, _tick, wipers);
            queue.TryWrite(in sample);
        }
    }

    private PhysicsTelemetry? ReadTelemetry() => solver is IPhysicsTelemetrySource source &&
        source.TryReadTelemetry(out PhysicsTelemetry telemetry) ? telemetry : null;
}
