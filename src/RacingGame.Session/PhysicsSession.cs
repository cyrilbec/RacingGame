using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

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
    /// <summary>For a <see cref="SimulationAudioEventKind.GearShift"/>: the shift goes to a lower gear.</summary>
    public bool Downshift { get; init; }
}
public readonly record struct ChassisScrapeState(bool Active, float SlideSpeedMps, float NormalForceNewtons,
    DamageZone Zone, System.Numerics.Vector3 ContactPointMeters);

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
    public SimulationRate Rate { get; } = Normalize(rate);
    public ITrackQuery? AssistTrack => assistTrack; // shared with the cars of the server
    private static SimulationRate Normalize(SimulationRate rate) => rate.FrequencyHz == 0 ? new(SimulationRate.ReferenceFrequencyHz) : rate;

    /// <summary>Maximum number of opponent cars.</summary>
    public const int MaxOpponents = CarWorld.MaxCars;

    // The cars stepped after the player (solvers, drivers, scheduler, workers): extracted to CarWorld.
    private CarWorld _world = new(Normalize(rate), assistTrack);
    // Light step: detected once; a solver without the interface goes through Step.
    private readonly IVehicleStepSource? _stepSource = solver as IVehicleStepSource;
    private VehicleStepResult _playerStep;
    // The cars stepped after the player are simulated by the local race server and reach the session through the connection.
    private IRaceConnection? _connection;
    private ILocalRaceServer? _localServer;
    private RemoteCarSet? _remote;

    /// <summary>Number of car pairs (opponents among themselves, and the player against an opponent) in closing contact resolved since the last <see cref="Reset"/>.</summary>
    public long CarContactCount => _world.ContactCount + _ghostContacts;

    /// <summary>
    /// Connects the session to the race: the opponents are simulated by <paramref name="localServer"/> (advanced after the player's step) and
    /// reach the session as messages of <paramref name="connection"/>. Call before the loop runs; without it the session is solo and pure.
    /// </summary>
    public void ConfigureRace(IRaceConnection connection, ILocalRaceServer? localServer, bool predictRemoteCars = false)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _localServer = localServer;
        _networkTrack = predictRemoteCars;
        _remote = new RemoteCarSet(Rate, connection.Local, predictRemoteCars);
        if (localServer is ILocalCarServer { World: { } world })
        {
            _world = world;
            ConfigureTrackStates();
        }
        ConfigureTrackEffects(localServer);
        ConfigureContacts();
        EnsureOpponentBuffers();
    }

    // Wake buffers, shared with the world: allocated once, when the world holds its first car.
    private void EnsureOpponentBuffers()
    {
        if (_world.Count == 0 || _wakes.Length > 0) return;
        AllocateWakeBuffers();
        _world.UseWakes(_wakes);
    }

    // Snapshot. Order: player solver, opponent solvers by index, water, rubber, timing. A part that is
    // absent or does not implement the contract writes nothing. Not saved: the session counters (_tick, _lastGear...), the
    // published queues, which belong to the run, not to the simulated world, and the state of the opponents' command sources.
    private TrackWaterState? _trackWater;

    /// <summary>Registers the water of the stage (stepped by the solver) so that the session snapshot covers it.</summary>
    public void ConfigureTrackWater(TrackWaterState water) { _trackWater = water; ConfigureTrackStates(); }

    private RacingGame.Physics.Weather.WindModel? _wind;

    /// <summary>Applies the wind of the model to the player and the opponents before each step, on the simulated clock of the published sky.</summary>
    public void ConfigureWind(RacingGame.Physics.Weather.WindModel wind) => _wind = wind ?? throw new ArgumentNullException(nameof(wind));

    private static int SizeOf(ISimulationStateStore? store) => store?.StateSizeBytes ?? 0;

    private static void SaveOne(ISimulationStateStore? store, Span<byte> destination, ref int offset)
    {
        if (store is null) return;
        store.SaveState(destination[offset..]);
        offset += store.StateSizeBytes;
    }

    private static void LoadOne(ISimulationStateStore? store, ReadOnlySpan<byte> source, ref int offset)
    {
        if (store is null) return;
        store.LoadState(source[offset..]);
        offset += store.StateSizeBytes;
    }

    public int StateSizeBytes =>
        SizeOf(solver as ISimulationStateStore) + _world.SolversStateSize + SizeOf(_trackWater) + SizeOf(_trackRubber) + SizeOf(_stage)
        + SizeOf(_tireState) + SizeOf(_mobileWorld) + _world.SchedulerStateSize;

    public void SaveState(Span<byte> destination)
    {
        int offset = 0;
        SaveOne(solver as ISimulationStateStore, destination, ref offset);
        offset += _world.SaveSolvers(destination[offset..]);
        SaveOne(_trackWater, destination, ref offset);
        SaveOne(_trackRubber, destination, ref offset);
        SaveOne(_stage, destination, ref offset);
        SaveOne(_tireState, destination, ref offset);
        SaveOne(_mobileWorld, destination, ref offset);
        _world.SaveScheduler(destination[offset..]);
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        int offset = 0;
        LoadOne(solver as ISimulationStateStore, source, ref offset);
        offset += _world.LoadSolvers(source[offset..]);
        LoadOne(_trackWater, source, ref offset);
        LoadOne(_trackRubber, source, ref offset);
        LoadOne(_stage, source, ref offset);
        LoadOne(_tireState, source, ref offset);
        LoadOne(_mobileWorld, source, ref offset);
        _world.LoadScheduler(source[offset..]);
        _world.AfterLoad();
        RepublishCars();
        _wakesStale = true;
    }

    private readonly StageTiming? _stage = course is { } value ? new StageTiming(value) : null;
    private readonly TripleBuffer<SteeringTorqueSample> _steering = new(default);
    private readonly SteeringBatchQueue _steeringBatches = new();
    private VehicleFrame _vehicle;
    private long _tick;
    private int _lastGear;
    private bool _lastBackfire;
    private bool _shiftAnnounced; // a shift through neutral was already announced: the engagement of the new gear is silent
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
    { _trackRubber = rubber; _replayRubber = replayStart?.Clone(); ConfigureTrackStates(); }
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
        // A server in a thread of its own (pipeline of the AI world) must be done before the queues and the ledger are touched.
        (_localServer as ILocalCarServer)?.WaitIdle();
        FlushHybridRecording();

        if (_trackRubber is { } rubber)
        {
            AttemptRubber = (_replayRubber ?? rubber.Grid).QuantizedCopy();
            rubber.Reset(AttemptRubber);
        }
        commands.Reset();
        ResetReplayUpload(in spawn);
        Array.Clear(_tireCompression);
        Array.Clear(_tirePeak);
        _mobileWorld?.Reset();
        _vehicle = solver.Reset(in spawn);
        _playerStep = VehicleStepResult.From(in _vehicle);
        EnsureOpponentBuffers();
        ResetContacts();
        ResetHybridRecording(nextAttempt);
        ResetCars(nextAttempt);
        ResetWakes();
        Attempt = nextAttempt;
        _tick = 0;
        _rollback?.Reset();
        ResetRollbackPresentation();
        _lastGear = _vehicle.State.Gear;
        _lastBackfire = false;
        _shiftAnnounced = false;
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
        SampleWildlifeTraffic();
        SteeringTorqueSample resetSample = new(Attempt, 0, Clock.GetTimestamp(), false, 0f);
        _steering.TryPublish(resetSample);
        _steeringBatches.Write(in resetSample);
        StageStatus stage = _stage?.Reset(new StageSample(_vehicle.State.PositionMeters, 0d)) ?? default;
        if (_hybrid is not null) RecordHybridStates(0);
        return PublishTrackside(new PublishedStep(Attempt, 0, 0d, _vehicle, stage)
        {
            Telemetry = ReadTelemetry(), Throttle01 = 0f,
            Opponents = CollectOpponents(), OpponentCount = (byte)PublishedOpponentCount, Race = CurrentRace
        });
    }


    public PublishedStep Advance() => Advance(out _);

    internal PublishedStep Advance(out bool steeringPublished)
    {
        _world.BeginBatch();
        try { return AdvanceCore(true, out steeringPublished); }
        finally { _world.EndBatch(); }
    }

    /// <summary>
    /// Runs <see cref="SimulationRate.SubStepsPerBatch"/> fixed steps, then publishes one steering sample that is the mean
    /// of those steps (the decimation to the 1 kHz force feedback rate).
    /// </summary>
    public PublishedStep AdvanceBatch(out bool steeringPublished)
    {
        _world.BeginBatch();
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
        finally { _world.EndBatch(); }
    }

    private SteeringTorqueAccumulator _steeringSum;

    private PublishedStep AdvanceCore(bool publishSteering, out bool steeringPublished)
    {
        steeringPublished = false;
        if (Attempt == 0)
            throw new InvalidOperationException("Reset the session before its first step.");

        long nextTick = checked(_tick + 1);
        _connection?.Drain(nextTick, _remote!);
        if (_hybridReplay is not null) BeginHybridReplayStep(nextTick);
        ApplyWind(nextTick);
        ComputeWakesIfDue();
        ApplyTireAmbient(nextTick);
        if (MeasureTireBarrierCost)
        {
            long costStart = Stopwatch.GetTimestamp();
            AdvanceTireBarriers();
            TireBarrierTicks += Stopwatch.GetTimestamp() - costStart;
            TireBarrierSteps++;
        }
        else AdvanceTireBarriers();
        if (_mobileWorld is { } mobiles)
        {
            mobiles.ContactCar(solver as IChassisCollisionBody);
            for (int i = 0; i < _world.Count; i++) mobiles.ContactCar(_world.Body(i));
            mobiles.Advance();
        }
        DriverStep step = new(nextTick, Rate.StepDeltaSeconds, Attempt);
        VehicleState state = _playerStep.State;
        DriverObservation observation = DriverObservation.FromState(
            state.PositionMeters, state.Orientation, state.LinearVelocityMps, state.EngineRpm,
            commands.UsesTarmacAssist ? assistTrack : null, _playerStep.GearChange, state.AngularVelocityRadPerSec.Z, _playerStep.WheelSpeedsRadPerSec);
        DriverInputs command = HoldingForTrack ? HeldCommand(in step) : commands.GetCommand(in step, in observation);
        float lockExcess = commands.SteeringLockExcessRadians;
        _smoother?.Advance();
        AdvanceHumanContacts(nextTick);
        _rollback?.BeginStep(nextTick, in command);
        if (_rollback is not null) OnRollbackStep(nextTick);
        if (_replayCorrections.Length > 0) ReplayCorrection(nextTick);
        // Network mode: the wheel effects of the player go to the journals of the step, which the session then replays and sends.
        _trackSync?.Bind();
        try
        {
            if (_stepSource is { } lightSource)
                _playerStep = _hybridReplay is not null ? lightSource.Advance(Rate.StepDeltaSeconds, in command, in _replayWakeNow)
                    : _world.Count == 0 ? lightSource.Advance(Rate.StepDeltaSeconds, in command)
                    : lightSource.Advance(Rate.StepDeltaSeconds, in command, in _wakes[0]);
            else
            {
                _vehicle = solver.Step(Rate.StepDeltaSeconds, in command);
                _playerStep = VehicleStepResult.From(in _vehicle);
            }
        }
        finally { _trackSync?.Unbind(); }
        _trackSync?.Commit(_connection!, nextTick);
        _tick = nextTick;
        if (SimulationHealth.FirstNonFinite(in _playerStep) is { } nonFinite)
            throw new SimulationFaultException(nextTick, nonFinite);
        if (_hybridReplay is not null) EndHybridReplayStep(nextTick);
        else if (_connection is { } connection)
        {
            ResolveRemoteContacts(connection, nextTick);
            if (_hybrid is not null) RecordHybridStep(nextTick);
            if (!HoldingForTrack)
            {
                StartGhostWindow(nextTick);
                PostPlayerState(connection, nextTick, in command);
                if (_upload is not null) StepReplayUpload(connection, nextTick);
            }
            _localServer?.AdvanceStep(nextTick);
        }
        SampleWildlifeTraffic();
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
            _hapticVibration?.TryWrite(in vibration);
        }
        if (_playerStep.State.Gear != _lastGear) AnnounceGearShift(_lastGear, _playerStep.State.Gear, telemetry);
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
        if (_smoother is not null) instant = SmoothTorque(in instant);
        if (Rate.SubStepsPerBatch > 1) _steeringSum.Add(in instant);
        if (publishSteering)
        {
            long publishedAt = Clock.GetTimestamp();
            Latency.NoteStep(Attempt, _tick, HoldingForTrack ? 0L : commands.InputTimestamp, publishedAt);
            SteeringTorqueSample published = (Rate.SubStepsPerBatch > 1 ? _steeringSum.Mean(in instant) : instant)
                with { Timestamp = publishedAt };
            steeringPublished = _steering.TryPublish(published);
            _steeringBatches.Write(in published);
        }

        double time = _tick / (double)Rate.FrequencyHz;
        _trackRubber?.PublishIfDue(time);
        StageStatus stage = _stage?.Advance(new StageSample(_playerStep.State.PositionMeters, time)) ?? default;
        if (!publishSteering) return default;
        VehicleFrame frame = ReadPlayerFrame();
        if (_smoother is not null) frame = _smoother.Apply(in frame);
        if (_wipers is { } publishedWipers)
            frame = frame with { Presentation = frame.Presentation with { Wipers = publishedWipers.Presentation() } };
        if (_hoodMount is { } publishedHood)
            frame = frame with { Presentation = frame.Presentation with { HoodMount = publishedHood.Presentation() } };
        // The step is large (10 kB): built once, never passed by value nor cloned; the opponent states (5 kB) are written only with opponents (zero otherwise).
        PublishedStep completed = new(Attempt, _tick, time, frame, stage)
        {
            Telemetry = telemetry, Scrape = _impactDetector.Scrape, Throttle01 = Math.Clamp(command.Throttle, 0f, 1f),
            Brake01 = Pedal01(command.Brake), Clutch01 = Pedal01(command.Clutch),
            SteeringWheelAngleRad = float.IsFinite(command.SteeringWheelAngleRad) ? command.SteeringWheelAngleRad : 0f,
            OpponentCount = (byte)PublishedOpponentCount, Race = CurrentRace,
            TracksideBuffer = CaptureTracksideBuffer(), TracksideObjectCount = _tracksideWork.Length
        };
        return _remote is { Count: > 0 } ? completed with { Opponents = CollectOpponents() } : completed;
    }

    /// <summary>Frame of the player at the last step: the pure readout of the light step, else the frame <c>Step</c> returned.</summary>
    private VehicleFrame ReadPlayerFrame() => _stepSource?.ReadFrame() ?? _vehicle;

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

    private PhysicsTelemetry? ReadTelemetry() => solver is IPhysicsTelemetrySource source &&
        source.TryReadTelemetry(out PhysicsTelemetry telemetry) ? telemetry : null;
}
