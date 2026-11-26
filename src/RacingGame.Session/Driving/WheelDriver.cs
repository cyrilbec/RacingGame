using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Driving;

/// <summary>Calibrated axes, with steering in [-1, 1] and pedals in [0, 1].</summary>
public readonly record struct WheelControls(bool IsAvailable, float Steering, float Throttle, float Brake, bool Handbrake);

public sealed class WheelDriver(float steeringRatio, GearboxConfiguration gearbox, bool antiLagEnabled,
    float maximumRoadWheelAngleRadians = 0.52f, float wheelRotationRangeDegrees = 900f) : IDriverCommandSource
{
    private readonly DriverTransmission _transmission = new(gearbox, antiLagEnabled);
    private readonly object _captureGate = new();
    private long _capturedAttempt = -1;
    private WheelControls _capturedControls;
    private bool _reversePending;

    /// <summary>Captures current levels and latches a reverse press until this attempt's next command.</summary>
    public void Capture(long attempt, in WheelControls controls, bool reversePressed)
    {
        lock (_captureGate)
        {
            if (attempt != _capturedAttempt || !controls.IsAvailable)
                _reversePending = false;

            _capturedAttempt = attempt;
            _capturedControls = controls;
            _reversePending |= controls.IsAvailable && reversePressed;
        }
    }

    /// <summary>Physical wheel rotation beyond the vehicle lock at the last command. Simulation thread only.</summary>
    public float SteeringLockExcessRadians { get; private set; }

    public void Reset()
    {
        _transmission.Reset();
        SteeringLockExcessRadians = 0f;
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        SteeringLockExcessRadians = 0f;
        WheelControls controls;
        bool reverse;
        lock (_captureGate)
        {
            if (_capturedAttempt != step.Attempt) return new DriverInputs { RequestedGear = 1 };
            controls = _capturedControls;
            reverse = _reversePending;
            _reversePending = false;
        }

        if (!controls.IsAvailable) return default;

        long stepNumber = step.StepNumber;
        // Only one shift can take effect at a step, even if several polls reported presses.
        if (reverse && _transmission.CanReverse(in observation, controls.Throttle))
            _transmission.RequestGear(stepNumber, _transmission.Gear < 0 ? 1 : -1);
        else
            _transmission.ApplyAutomaticShift(stepNumber, in observation, controls.Throttle);

        float physical = DriverControlRamps.PhysicalWheelAngle(controls.Steering, wheelRotationRangeDegrees);
        float vehicleLock = DriverControlRamps.VehicleLock(steeringRatio, maximumRoadWheelAngleRadians);
        float steering = Math.Clamp(physical, -vehicleLock, vehicleLock);
        SteeringLockExcessRadians = physical - steering;
        return _transmission.CreateCommand(stepNumber, steering,
            controls.Throttle, controls.Brake, controls.Handbrake ? 1f : 0f, solverShifts: observation.GearChange.HasValue);
    }
}
