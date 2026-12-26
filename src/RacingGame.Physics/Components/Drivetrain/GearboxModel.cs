using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Per-substep values the gearbox reads from the driver and the rest of the solver.</summary>
internal readonly record struct GearboxInputs(int RequestedGear, bool ManualGate, bool ManualClutch, float Clutch,
    float EngineRpm, float EngineCutRpm, Vector3 Velocity, Quaternion Orientation, float Throttle = 0f);

/// <summary>Gear selection state machine: shift phases, engagement checks and the torque, blip and clutch commands of a shift.</summary>
internal sealed class GearboxModel
{
    private const float ReverseEngagementSpeedMps = .75f;
    private int _engagedGear;
    private int _shiftOriginGear;
    private int _shiftTargetGear;
    private float _shiftElapsed;
    private float _shiftDrivenWheelSpeed;
    private float _shiftTargetInputRpm;
    /// <summary>Throttle plate opening during a shift, in [0, 1]: the downshift blip, and the whole shift with actuators.</summary>
    private float _plateOpening;
    /// <summary>Travel of the clutch actuator, 1 = closed.</summary>
    private float _clutchTravel = 1f;
    /// <summary>Engine speed as the blip controller reads it, late by its sensor time.</summary>
    private float _measuredRpm;
    private GearShiftPhase _shiftPhase;
    private GearEngagementRefusal _gearRefusal;

    private GearboxBehavior _behavior = GearboxBehavior.Default;

    /// <summary>Behavior of the configured gearbox kind, fixed by <see cref="Configure"/>.</summary>
    public GearboxBehavior Behavior => _behavior;

    /// <summary>Chooses the behavior once per vehicle specs; never called from the solver step.</summary>
    public void Configure(in VehicleSpecs specs) => _behavior = GearboxBehavior.From(Settings(in specs).Kind);

    public int EngagedGear => _engagedGear;
    public int ShiftTargetGear => _shiftTargetGear;
    public GearShiftPhase ShiftPhase => _shiftPhase;
    /// <summary>Driven wheel speed latched by the last <see cref="Update"/>, in rad/s.</summary>
    public float ShiftDrivenWheelSpeed => _shiftDrivenWheelSpeed;

    /// <summary>Part of the combustion torque left by the ignition timing of the blip, in [0, 1].</summary>
    public float BlipSpark { get; private set; } = 1f;

    public static GearChangeSpecs Settings(in VehicleSpecs specs) => specs.GearChange ??
        GearChangeSpecs.FromTransmission(specs.TorqueConverterStallRpm, specs.Turbo.ShiftIgnitionCutSeconds);

    public static float GearRatio(in VehicleSpecs specs, int gear)
    {
        if (gear == -1) return -specs.ReverseGearRatio;
        if (gear <= 0 || specs.ForwardGearRatios is null) return 0f;
        return gear <= specs.ForwardGearRatios.Length ? specs.ForwardGearRatios[gear - 1] : 0f;
    }

    public GearChangeTelemetry Read(int requestedGear) => new(requestedGear, _engagedGear, _shiftPhase,
        _gearRefusal, _shiftDrivenWheelSpeed, _shiftTargetInputRpm);

    public void Reset(int gear)
    {
        _engagedGear = _shiftOriginGear = _shiftTargetGear = gear;
        _shiftElapsed = _shiftDrivenWheelSpeed = _shiftTargetInputRpm = _plateOpening = 0f;
        _clutchTravel = BlipSpark = 1f;
        _measuredRpm = 0f;
        _shiftPhase = GearShiftPhase.Idle;
        _gearRefusal = GearEngagementRefusal.None;
    }

    // _behavior is fixed by Configure (configuration): not saved.
    internal void Save(ref StateWriter w)
    {
        w.Write(_engagedGear); w.Write(_shiftOriginGear); w.Write(_shiftTargetGear);
        w.Write(_shiftElapsed); w.Write(_shiftDrivenWheelSpeed); w.Write(_shiftTargetInputRpm); w.Write(_plateOpening); w.Write(_clutchTravel); w.Write(_measuredRpm);
        w.WriteStruct(_shiftPhase); w.WriteStruct(_gearRefusal);
    }

    internal void Load(ref StateReader r)
    {
        _engagedGear = r.ReadInt32(); _shiftOriginGear = r.ReadInt32(); _shiftTargetGear = r.ReadInt32();
        _shiftElapsed = r.ReadSingle(); _shiftDrivenWheelSpeed = r.ReadSingle(); _shiftTargetInputRpm = r.ReadSingle(); _plateOpening = r.ReadSingle(); _clutchTravel = r.ReadSingle(); _measuredRpm = r.ReadSingle();
        _shiftPhase = r.ReadStruct<GearShiftPhase>(); _gearRefusal = r.ReadStruct<GearEngagementRefusal>();
    }

    public (float CombustionScale, float Blip, float Clutch) Update(in VehicleSpecs specs, in GearboxInputs inputs,
        float drivenWheelSpeed, float dt)
    {
        GearChangeSpecs settings = Settings(in specs);
        GearShiftTuning tune = settings.Tune;
        int request = inputs.RequestedGear;
        _measuredRpm = Follow(_measuredRpm, inputs.EngineRpm, tune.BlipSensorSeconds, dt);
        BlipSpark = 1f;
        _shiftDrivenWheelSpeed = drivenWheelSpeed;
        _shiftTargetInputRpm = MathF.Abs(drivenWheelSpeed * GearRatio(in specs, request) * specs.FinalDriveRatio) *
            PowertrainModel.RpmPerRadPerSecond;
        bool manualGate = _behavior.AllowsManualGate && inputs.ManualGate;

        if (request == 0)
        {
            // Selecting neutral must always release the drivetrain, including during a pending shift.
            _engagedGear = _shiftOriginGear = _shiftTargetGear = 0;
            SetShiftPhase(GearShiftPhase.Idle);
            _gearRefusal = GearEngagementRefusal.None;
            return (1f, -1f, 0f);
        }

        if (_shiftPhase == GearShiftPhase.Idle || request != _shiftTargetGear)
        {
            // A shift asked for while the last one ends starts from where the actuators are.
            (float plate, float travel) = _shiftPhase == GearShiftPhase.Idle || !tune.HasActuators ? (inputs.Throttle, 1f) : (_plateOpening, _clutchTravel);
            _shiftTargetGear = request;
            SetShiftPhase(GearShiftPhase.Idle);
            if (request == _engagedGear)
            {
                _gearRefusal = GearEngagementRefusal.None;
                return (1f, -1f, 0f);
            }

            _shiftOriginGear = _engagedGear;
            _gearRefusal = CheckGearEngagement(in specs, in inputs, in settings, manualGate);
            if (_gearRefusal != GearEngagementRefusal.None) return (1f, -1f, 0f);
            SetShiftPhase(GearShiftPhase.TorqueReduction);
            if (UsesActuators(in tune, manualGate)) (_plateOpening, _clutchTravel) = (plate, travel);
        }

        if (_shiftPhase == GearShiftPhase.TorqueReduction && _shiftElapsed >= settings.TorqueReductionSeconds)
        {
            if (!_behavior.KeepsGearEngagedDuringShift) _engagedGear = 0;
            SetShiftPhase(GearShiftPhase.Synchronization);
        }
        // Clutch open, the dogs only have the light input shaft to stop: they do not wait for the engine speed.
        if (_shiftPhase == GearShiftPhase.Synchronization && _engagedGear == 0 && UsesActuators(in tune, manualGate) &&
            _shiftElapsed >= tune.DogEngageSeconds &&
            CheckGearEngagement(in specs, in inputs, in settings, manualGate) == GearEngagementRefusal.None)
            _engagedGear = _shiftTargetGear;
        if (_shiftPhase == GearShiftPhase.Synchronization && _shiftElapsed >= settings.SynchronizationSeconds)
        {
            // The blip only raises the engine speed: an engine already above the target has nothing to wait for.
            bool dogStillMatching = Blips(in settings, manualGate) &&
                _shiftTargetInputRpm - _measuredRpm > tune.BlipMatchToleranceRpm + tune.BlipMatchToleranceFraction * _shiftTargetInputRpm &&
                _shiftElapsed < settings.SynchronizationSeconds + tune.BlipSettleSeconds;
            if (!dogStillMatching) SetShiftPhase(GearShiftPhase.Engagement);
        }
        if (_shiftPhase == GearShiftPhase.Engagement && _shiftElapsed >= settings.EngagementSeconds)
        {
            // Wheel speeds can change while the ratio is open, e.g. when the tires regain grip.
            _gearRefusal = CheckGearEngagement(in specs, in inputs, in settings, manualGate);
            if (_gearRefusal == GearEngagementRefusal.None)
            {
                _engagedGear = _shiftTargetGear;
                SetShiftPhase(GearShiftPhase.TorqueRecovery);
            }
        }
        if (_shiftPhase == GearShiftPhase.TorqueRecovery && _shiftElapsed >= settings.TorqueRecoverySeconds &&
            (RecoverySpeedExcess(in inputs, in settings) < tune.RecoveryExcessOnsetRpm ||
             _shiftElapsed >= settings.TorqueRecoverySeconds + tune.RecoveryExcessTimeoutSeconds))
            SetShiftPhase(GearShiftPhase.Idle);

        StepActuators(in inputs, in settings, manualGate, dt);
        var command = ShiftCommand(in inputs, in settings, manualGate);
        _shiftElapsed += dt;
        return command;
    }

    private GearEngagementRefusal CheckGearEngagement(in VehicleSpecs specs, in GearboxInputs inputs,
        in GearChangeSpecs settings, bool manualGate)
    {
        float forwardSpeed = Vector3.Transform(inputs.Velocity, Quaternion.Inverse(inputs.Orientation)).X;
        if (_shiftTargetGear == -1 && MathF.Abs(forwardSpeed) >= ReverseEngagementSpeedMps ||
            _shiftTargetGear > 0 && _shiftOriginGear == -1 && MathF.Abs(forwardSpeed) >= ReverseEngagementSpeedMps)
            return GearEngagementRefusal.ReverseSpeed;

        float roadInputRpm = MathF.Abs(forwardSpeed / specs.DrivenWheelRadiusMeters *
            GearRatio(in specs, _shiftTargetGear) * specs.FinalDriveRatio) * PowertrainModel.RpmPerRadPerSecond;
        if (!manualGate && MathF.Max(_shiftTargetInputRpm, roadInputRpm) >= inputs.EngineCutRpm)
            return GearEngagementRefusal.Overrev;

        // With the clutch open, the synchronizer only matches the free input shaft to the chosen ratio.
        float matchTolerance = MathF.Min(settings.ManualMatchToleranceRpm,
            settings.Tune.MatchToleranceBaseRpm + settings.Tune.MatchToleranceFraction * _shiftTargetInputRpm);
        float clutchBitePoint = (specs.ClutchDynamics ?? PowertrainModel.DefaultClutch).BitePedalPosition;
        if (manualGate && inputs.Clutch < clutchBitePoint && MathF.Abs(inputs.EngineRpm - _shiftTargetInputRpm) > matchTolerance)
            return GearEngagementRefusal.ClutchOrRevMatch;

        return GearEngagementRefusal.None;
    }

    private (float CombustionScale, float Blip, float Clutch) ShiftCommand(in GearboxInputs inputs,
        in GearChangeSpecs settings, bool manualGate)
    {
        if (_shiftPhase == GearShiftPhase.Idle || manualGate) return (1f, -1f, 0f);

        if (UsesActuators(settings.Tune, manualGate))
            return (1f, _plateOpening, inputs.ManualClutch ? 0f : 1f - _clutchTravel * _clutchTravel);
        bool forwardShift = _shiftOriginGear > 0 && _shiftTargetGear > 0;
        float torqueScale = !forwardShift ? 1f : _behavior.ForwardShiftTorqueScale;
        float clutch = _behavior.UsesFixedShiftClutch ? _behavior.FixedShiftClutch : inputs.ManualClutch ? 0f : 1f;

        if (_shiftPhase == GearShiftPhase.TorqueReduction)
        {
            float blend = Math.Clamp(_shiftElapsed / settings.TorqueReductionSeconds, 0f, 1f);
            return (_behavior.CutsTorqueAtOnce ? torqueScale : float.Lerp(1f, torqueScale, blend), -1f, clutch * blend);
        }
        if (_shiftPhase == GearShiftPhase.TorqueRecovery)
        {
            float blend = Math.Clamp(_shiftElapsed / settings.TorqueRecoverySeconds, 0f, 1f);
            blend *= blend * (3f - 2f * blend);
            float recovery = float.Lerp(torqueScale, 1f, blend);
            float speedExcess = RecoverySpeedExcess(in inputs, in settings);
            GearShiftTuning tune = settings.Tune;
            if (speedExcess > tune.RecoveryExcessOnsetRpm)
                recovery = MathF.Min(recovery, 1f - tune.RecoveryExcessReduction *
                    Unit((speedExcess - tune.RecoveryExcessOnsetRpm) / tune.RecoveryExcessSpanRpm));
            return (recovery, -1f, clutch * (1f - blend));
        }
        // The combustion controller still owns the cut.
        if (DogDownshift && _gearRefusal == GearEngagementRefusal.None) return (1f, _plateOpening, clutch);
        return (torqueScale, -1f, clutch);
    }

    private bool DogDownshift => _behavior.MatchesDogDownshift && _shiftTargetGear > 0 && _shiftTargetGear < _shiftOriginGear;

    private bool Blips(in GearChangeSpecs settings, bool manualGate) => DogDownshift && !manualGate && settings.BlipThrottle > 0f;

    private bool UsesActuators(in GearShiftTuning tune, bool manualGate) =>
        tune.HasActuators && !manualGate && _shiftOriginGear > 0 && _shiftTargetGear > 0;

    /// <summary>
    /// Throttle plate and clutch of the shift, each with its own lag. The blip request follows the speed gap and the plate follows the
    /// request; it starts to open while the old gear unloads. With actuators the plate closes for an upshift and goes back to the
    /// driver as the dogs engage, then the clutch closes on the new gear: the engine speed is whatever these torques make of it.
    /// </summary>
    private void StepActuators(in GearboxInputs inputs, in GearChangeSpecs settings, bool manualGate, float dt)
    {
        GearShiftTuning tune = settings.Tune;
        bool open = Blips(in settings, manualGate) && _gearRefusal == GearEngagementRefusal.None &&
            _shiftPhase is GearShiftPhase.TorqueReduction or GearShiftPhase.Synchronization or GearShiftPhase.Engagement;
        float request = open
            ? Unit((_shiftTargetInputRpm * (1f + tune.BlipTargetMarginFraction) + tune.BlipTargetMarginRpm - _measuredRpm) / tune.BlipSpanRpm) * settings.BlipThrottle
            : 0f;
        if (open)
        {
            float onset = tune.BlipRetardOnsetFraction * inputs.EngineCutRpm;
            BlipSpark = 1f - tune.BlipRetardFraction * Unit((inputs.EngineRpm - onset) / MathF.Max(1f, inputs.EngineCutRpm - onset));
        }
        if (UsesActuators(in tune, manualGate))
        {
            bool closing = _shiftPhase == GearShiftPhase.TorqueRecovery;
            if (closing || _shiftPhase == GearShiftPhase.Engagement && _gearRefusal == GearEngagementRefusal.None) request = inputs.Throttle;
            _clutchTravel = Follow(_clutchTravel, closing ? 1f : 0f, closing ? tune.ClutchCloseSeconds : tune.ClutchOpenSeconds, dt);
        }
        _plateOpening = Follow(_plateOpening, request, request > _plateOpening ? tune.BlipOpenSeconds : tune.BlipCloseSeconds, dt);
    }

    private static float Follow(float value, float target, float seconds, float dt) =>
        value + (target - value) * (seconds > 0f ? 1f - MathF.Exp(-dt / seconds) : 1f);

    private float RecoverySpeedExcess(in GearboxInputs inputs, in GearChangeSpecs settings) =>
        !inputs.ManualClutch && _behavior.LimitsRecoverySpeedExcess && !settings.Tune.HasActuators &&
        _shiftOriginGear > 0 && _shiftTargetGear > _shiftOriginGear
            ? inputs.EngineRpm - _shiftTargetInputRpm
            : 0f;

    private void SetShiftPhase(GearShiftPhase phase)
    {
        _shiftPhase = phase;
        _shiftElapsed = 0f;
        if (phase == GearShiftPhase.Idle) (_plateOpening, _clutchTravel) = (0f, 1f);
    }

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
