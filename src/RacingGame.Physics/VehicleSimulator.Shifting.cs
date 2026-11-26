using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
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

    private GearChangeSpecs GearChangeSettings => _specs.GearChange ??
        GearChangeSpecs.FromTransmission(_specs.TorqueConverterStallRpm, _specs.Turbo.ShiftIgnitionCutSeconds);

    private GearChangeTelemetry ReadGearChange() => new(_inputs.RequestedGear, _engagedGear, _shiftPhase,
        _gearRefusal, _shiftDrivenWheelSpeed, _shiftTargetInputRpm);

    private void ResetGearChange(int gear)
    {
        _engagedGear = _shiftOriginGear = _shiftTargetGear = gear;
        _shiftElapsed = _shiftDrivenWheelSpeed = _shiftTargetInputRpm = 0f;
        _shiftPhase = GearShiftPhase.Idle;
        _gearRefusal = GearEngagementRefusal.None;
    }

    private (float CombustionScale, float Blip, float Clutch) UpdateGearChange(float drivenWheelSpeed, float dt)
    {
        GearChangeSpecs settings = GearChangeSettings;
        int request = _inputs.RequestedGear;
        _shiftDrivenWheelSpeed = drivenWheelSpeed;
        _shiftTargetInputRpm = MathF.Abs(drivenWheelSpeed * GetGearRatio(request) * _specs.FinalDriveRatio) * RpmPerRadPerSecond;
        bool manualGate = settings.Kind == GearboxKind.Synchronized && _inputs.ManualGate;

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
            _gearRefusal = CheckGearEngagement(in settings, manualGate);
            if (_gearRefusal != GearEngagementRefusal.None) return (1f, -1f, 0f);
            SetShiftPhase(GearShiftPhase.TorqueReduction);
        }

        if (_shiftPhase == GearShiftPhase.TorqueReduction && _shiftElapsed >= settings.TorqueReductionSeconds)
        {
            if (settings.Kind != GearboxKind.Planetary) _engagedGear = 0;
            SetShiftPhase(GearShiftPhase.Synchronization);
        }
        if (_shiftPhase == GearShiftPhase.Synchronization && _shiftElapsed >= settings.SynchronizationSeconds)
        {
            bool dogStillMatching = settings.Kind == GearboxKind.Dog && _shiftOriginGear > _shiftTargetGear &&
                _shiftTargetGear > 0 && settings.BlipThrottle > 0f &&
                MathF.Abs(_engineRpm - _shiftTargetInputRpm) > settings.ManualMatchToleranceRpm &&
                _shiftElapsed < settings.SynchronizationSeconds + .10f;
            if (!dogStillMatching) SetShiftPhase(GearShiftPhase.Engagement);
        }
        if (_shiftPhase == GearShiftPhase.Engagement && _shiftElapsed >= settings.EngagementSeconds)
        {
            // Wheel speeds can change while the ratio is open, e.g. when the tires regain grip.
            _gearRefusal = CheckGearEngagement(in settings, manualGate);
            if (_gearRefusal == GearEngagementRefusal.None)
            {
                _engagedGear = _shiftTargetGear;
                SetShiftPhase(GearShiftPhase.TorqueRecovery);
            }
        }
        if (_shiftPhase == GearShiftPhase.TorqueRecovery && _shiftElapsed >= settings.TorqueRecoverySeconds &&
            (RecoverySpeedExcess(in settings) < 180f || _shiftElapsed >= settings.TorqueRecoverySeconds + .33f))
            SetShiftPhase(GearShiftPhase.Idle);

        var command = ShiftCommand(in settings, manualGate);
        _shiftElapsed += dt;
        return command;
    }

    private float ClutchBitePoint => (_specs.ClutchDynamics ?? DefaultClutch).BitePedalPosition;

    private GearEngagementRefusal CheckGearEngagement(in GearChangeSpecs settings, bool manualGate)
    {
        float forwardSpeed = Vector3.Transform(_velocity, Quaternion.Inverse(_orientation)).X;
        if (_shiftTargetGear == -1 && MathF.Abs(forwardSpeed) >= ReverseEngagementSpeedMps ||
            _shiftTargetGear > 0 && _shiftOriginGear == -1 && MathF.Abs(forwardSpeed) >= ReverseEngagementSpeedMps)
            return GearEngagementRefusal.ReverseSpeed;

        float roadInputRpm = MathF.Abs(forwardSpeed / _specs.WheelRadiusMeters *
            GetGearRatio(_shiftTargetGear) * _specs.FinalDriveRatio) * RpmPerRadPerSecond;
        if (!manualGate && MathF.Max(_shiftTargetInputRpm, roadInputRpm) >= _engineLimiter.CutRpm)
            return GearEngagementRefusal.Overrev;

        // With the clutch open, the synchronizer only matches the free input shaft to the chosen ratio.
        float matchTolerance = MathF.Min(settings.ManualMatchToleranceRpm, 200f + .13f * _shiftTargetInputRpm);
        if (manualGate && _inputs.Clutch < ClutchBitePoint && MathF.Abs(_engineRpm - _shiftTargetInputRpm) > matchTolerance)
            return GearEngagementRefusal.ClutchOrRevMatch;

        return GearEngagementRefusal.None;
    }

    private (float CombustionScale, float Blip, float Clutch) ShiftCommand(in GearChangeSpecs settings, bool manualGate)
    {
        if (_shiftPhase == GearShiftPhase.Idle || manualGate) return (1f, -1f, 0f);

        bool forwardShift = _shiftOriginGear > 0 && _shiftTargetGear > 0;
        bool dogDownshift = forwardShift && settings.Kind == GearboxKind.Dog && _shiftTargetGear < _shiftOriginGear;
        float torqueScale = !forwardShift ? 1f : settings.Kind == GearboxKind.Planetary ? .55f : 0f;
        float clutch = settings.Kind == GearboxKind.Planetary ? .55f : _inputs.ManualClutch ? 0f : 1f;

        if (_shiftPhase == GearShiftPhase.TorqueReduction)
        {
            float blend = Math.Clamp(_shiftElapsed / settings.TorqueReductionSeconds, 0f, 1f);
            return (settings.Kind == GearboxKind.Dog ? torqueScale : float.Lerp(1f, torqueScale, blend), -1f, clutch * blend);
        }
        if (_shiftPhase == GearShiftPhase.TorqueRecovery)
        {
            float blend = Math.Clamp(_shiftElapsed / settings.TorqueRecoverySeconds, 0f, 1f);
            blend *= blend * (3f - 2f * blend);
            float recovery = float.Lerp(torqueScale, 1f, blend);
            float speedExcess = RecoverySpeedExcess(in settings);
            if (speedExcess > 180f)
                recovery = MathF.Min(recovery, 1f - 0.84f * Unit((speedExcess - 180f) / 720f));
            return (recovery, -1f, clutch * (1f - blend));
        }
        if (dogDownshift && _gearRefusal == GearEngagementRefusal.None)
        {
            // Feed the gap into a bounded throttle request. The combustion controller still owns the cut.
            float blip = Math.Clamp((_shiftTargetInputRpm + 80f - _engineRpm) / 600f, 0f, 1f) * settings.BlipThrottle;
            return (1f, blip, clutch);
        }
        return (torqueScale, -1f, clutch);
    }

    private float RecoverySpeedExcess(in GearChangeSpecs settings) =>
        !_inputs.ManualClutch && settings.Kind != GearboxKind.Planetary &&
        _shiftOriginGear > 0 && _shiftTargetGear > _shiftOriginGear
            ? _engineRpm - _shiftTargetInputRpm
            : 0f;

    private void SetShiftPhase(GearShiftPhase phase)
    {
        _shiftPhase = phase;
        _shiftElapsed = 0f;
    }
}
