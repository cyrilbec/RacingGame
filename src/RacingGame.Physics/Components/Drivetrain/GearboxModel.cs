using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Per-substep values the gearbox reads from the driver and the rest of the solver.</summary>
internal readonly record struct GearboxInputs(int RequestedGear, bool ManualGate, bool ManualClutch, float Clutch,
    float EngineRpm, float EngineCutRpm, Vector3 Velocity, Quaternion Orientation);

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
        _shiftElapsed = _shiftDrivenWheelSpeed = _shiftTargetInputRpm = 0f;
        _shiftPhase = GearShiftPhase.Idle;
        _gearRefusal = GearEngagementRefusal.None;
    }

    // _behavior is fixed by Configure (configuration): not saved.
    internal void Save(ref StateWriter w)
    {
        w.Write(_engagedGear); w.Write(_shiftOriginGear); w.Write(_shiftTargetGear);
        w.Write(_shiftElapsed); w.Write(_shiftDrivenWheelSpeed); w.Write(_shiftTargetInputRpm);
        w.WriteStruct(_shiftPhase); w.WriteStruct(_gearRefusal);
    }

    internal void Load(ref StateReader r)
    {
        _engagedGear = r.ReadInt32(); _shiftOriginGear = r.ReadInt32(); _shiftTargetGear = r.ReadInt32();
        _shiftElapsed = r.ReadSingle(); _shiftDrivenWheelSpeed = r.ReadSingle(); _shiftTargetInputRpm = r.ReadSingle();
        _shiftPhase = r.ReadStruct<GearShiftPhase>(); _gearRefusal = r.ReadStruct<GearEngagementRefusal>();
    }

    public (float CombustionScale, float Blip, float Clutch) Update(in VehicleSpecs specs, in GearboxInputs inputs,
        float drivenWheelSpeed, float dt)
    {
        GearChangeSpecs settings = Settings(in specs);
        GearShiftTuning tune = settings.Tune;
        int request = inputs.RequestedGear;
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
        }

        if (_shiftPhase == GearShiftPhase.TorqueReduction && _shiftElapsed >= settings.TorqueReductionSeconds)
        {
            if (!_behavior.KeepsGearEngagedDuringShift) _engagedGear = 0;
            SetShiftPhase(GearShiftPhase.Synchronization);
        }
        if (_shiftPhase == GearShiftPhase.Synchronization && _shiftElapsed >= settings.SynchronizationSeconds)
        {
            bool dogStillMatching = _behavior.MatchesDogDownshift && _shiftOriginGear > _shiftTargetGear &&
                _shiftTargetGear > 0 && settings.BlipThrottle > 0f &&
                MathF.Abs(inputs.EngineRpm - _shiftTargetInputRpm) > settings.ManualMatchToleranceRpm &&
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

        bool forwardShift = _shiftOriginGear > 0 && _shiftTargetGear > 0;
        bool dogDownshift = forwardShift && _behavior.MatchesDogDownshift && _shiftTargetGear < _shiftOriginGear;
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
        if (dogDownshift && _gearRefusal == GearEngagementRefusal.None)
        {
            // Feed the gap into a bounded throttle request. The combustion controller still owns the cut.
            float blip = Math.Clamp((_shiftTargetInputRpm + settings.Tune.BlipTargetMarginRpm - inputs.EngineRpm) / settings.Tune.BlipSpanRpm, 0f, 1f) *
                settings.BlipThrottle;
            return (1f, blip, clutch);
        }
        return (torqueScale, -1f, clutch);
    }

    private float RecoverySpeedExcess(in GearboxInputs inputs, in GearChangeSpecs settings) =>
        !inputs.ManualClutch && _behavior.LimitsRecoverySpeedExcess &&
        _shiftOriginGear > 0 && _shiftTargetGear > _shiftOriginGear
            ? inputs.EngineRpm - _shiftTargetInputRpm
            : 0f;

    private void SetShiftPhase(GearShiftPhase phase)
    {
        _shiftPhase = phase;
        _shiftElapsed = 0f;
    }

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
