using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Driving;

internal sealed class DriverTransmission(GearboxConfiguration gearbox, bool antiLagEnabled, AutomaticShiftPolicy? policy = null)
{
    private const int ShiftCooldownSteps = 136;
    private const int ClutchSteps = 40;
    private const float ReverseSpeedLimitMps = 0.75f;
    private const float ReverseThrottleLimit = 0.05f;
    private long _nextShiftStep;
    private long _clutchReleaseStep;

    public int Gear { get; private set; } = 1;
    public bool HasShiftSchedule => policy is not null || gearbox.ShiftSchedule is not null;
    public int? AutomaticRequest { get; private set; }
    public ShiftRefusal AutomaticRefusal { get; private set; }

    public void Reset(int startingGear = 1)
    {
        Gear = startingGear;
        _nextShiftStep = _clutchReleaseStep = 0;
        ClearAutomaticRequest();
    }

    public void ApplyAutomaticShift(long step, in DriverObservation observation, float throttle)
    {
        if (Gear < 1 || step < _nextShiftStep || observation.GearChange is { Phase: not GearShiftPhase.Idle }) return;
        int target = policy?.SelectGear(Gear, in observation, throttle) ??
            gearbox.SelectForwardGear(Gear, observation.EngineRpm, observation.SpeedMps, throttle);
        if (target == Gear) return;
        AutomaticRequest = target;
        if (target < Gear && policy?.WouldOverrev(target, in observation) == true)
            AutomaticRefusal = ShiftRefusal.Overrev;
        else
            RequestGear(step, target);
    }

    public void ClearAutomaticRequest()
    {
        AutomaticRequest = null;
        AutomaticRefusal = ShiftRefusal.None;
    }

    public bool RequestGear(long step, int gear, bool allowDuringCooldown = false)
    {
        if (Gear == gear) return true;
        if (!allowDuringCooldown && step < _nextShiftStep) return false;
        bool usesConverter = Gear > 0 && gear > 0 && gearbox.TorqueConverterStallRpm > 0f;
        Gear = gear;
        _nextShiftStep = step + ShiftCooldownSteps;
        _clutchReleaseStep = usesConverter ? step : step + ClutchSteps;
        return true;
    }

    public void SelectNeutral()
    {
        Gear = 0;
        _clutchReleaseStep = 0;
    }

    public bool CanReverse(in DriverObservation observation, float throttle) =>
        observation.SpeedMps < ReverseSpeedLimitMps && throttle < ReverseThrottleLimit;

    public ShiftRefusal RequestManualGear(long step, int gear, in DriverObservation observation, float throttle,
        bool manualGate, bool allowImmediateReverseFromNeutral = false)
    {
        if (gear == 0)
        {
            SelectNeutral();
            return ShiftRefusal.None;
        }
        if (gear < -1 || gear > gearbox.ForwardRatios.Count || (gear == -1 && !(gearbox.ReverseRatio > 0f)))
            return ShiftRefusal.UnavailableGear;
        if (Gear == gear) return ShiftRefusal.None;

        // Neutral can separate a change of direction from the previous gear, so consider actual motion too.
        if (gear == -1 || Gear == -1 || observation.ForwardSpeedMps <= -ReverseSpeedLimitMps)
        {
            if (!(observation.SpeedMps < ReverseSpeedLimitMps)) return ShiftRefusal.ReverseSpeed;
            if (!(throttle < ReverseThrottleLimit)) return ShiftRefusal.ReverseThrottle;
        }
        if (!manualGate && (Gear == 0 || gear < Gear) && policy?.WouldOverrev(gear, in observation) == true)
            return ShiftRefusal.Overrev;
        // The lower gear is in once the torque recovers: the next downshift of a series need not wait for the end of the recovery.
        bool shifting = observation.GearChange is { Phase: not GearShiftPhase.Idle } change &&
            !(change.Phase == GearShiftPhase.TorqueRecovery && gear > 0 && gear < Gear);
        if (shifting && !manualGate)
            return ShiftRefusal.ShiftCooldown;
        return RequestGear(step, gear, allowImmediateReverseFromNeutral && Gear == 0 && gear == -1)
            ? ShiftRefusal.None : ShiftRefusal.ShiftCooldown;
    }

    public DriverInputs CreateCommand(long step, float steeringAngle, float throttle, float brake, float handbrake,
        float? manualClutch = null, bool manualGate = false, bool solverShifts = false, bool digitalClutch = false) => new()
    {
        SteeringWheelAngleRad = steeringAngle,
        Throttle = throttle,
        Brake = brake,
        Handbrake = handbrake,
        AntiLagEnabled = antiLagEnabled,
        Clutch = manualClutch ?? (!solverShifts && step < _clutchReleaseStep ? 1f : 0f),
        ManualClutch = manualClutch.HasValue && !digitalClutch,
        DigitalClutch = manualClutch.HasValue && digitalClutch,
        ManualGate = manualGate,
        RequestedGear = Gear
    };
}
