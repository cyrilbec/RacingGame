using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Driving;

public readonly record struct KeyboardControls(bool Up, bool Down, bool Left, bool Right, bool Handbrake);

/// <summary>Compatibility adapter for the original keyboard actions and automatic policy.</summary>
public sealed class KeyboardDriver(float steeringRatio, float steeringRateRadPerSecond, float wheelbaseMeters,
    GearboxConfiguration gearbox, bool antiLagEnabled) : IDriverCommandSource
{
    private static readonly DriverControlSettings Settings = new(TransmissionMode.Automatic, LegacyKeyboardReverse: true);
    private readonly ConfiguredDriver _driver = new(steeringRatio, 0.52f, steeringRateRadPerSecond, wheelbaseMeters,
        gearbox, antiLagEnabled);

    public bool UsesTarmacAssist => true;

    public void Capture(long attempt, in KeyboardControls controls) => _driver.Capture(attempt, 0, in Settings,
        new NormalizedDrivingControls
        {
            Enabled = true,
            Steering = (controls.Left ? 1f : 0f) - (controls.Right ? 1f : 0f),
            Throttle = controls.Up ? 1f : 0f,
            Brake = controls.Down ? 1f : 0f,
            Handbrake = controls.Handbrake ? 1f : 0f,
            DigitalSteering = true,
            DigitalThrottle = true,
            DigitalBrake = true
        });

    public void Reset() => _driver.Reset();

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
        _driver.GetCommand(in step, in observation);
}
