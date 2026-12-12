namespace RacingGame.Physics.Contracts;

/// <summary>Raw driver commands. Steering is in radians; controls are normalized to [0, 1].</summary>
public struct DriverInputs
{
    public float SteeringWheelAngleRad;
    public float Throttle;
    public float Brake;
    public float Handbrake;
    /// <summary>Enables anti-lag during lift-off and sequential shifts.</summary>
    public bool AntiLagEnabled;
    public float Clutch;
    public bool RestartEngine;
    /// <summary>Pit-lane speed limiter engaged. Ignored by a vehicle without a <c>pitLimiter</c> section.</summary>
    public bool PitLimiter;
    /// <summary>Position of the wiper stalk. Ignored by a vehicle without a <c>visual.wipers</c> section; the AI and the ghosts leave it Off.</summary>
    public RacingGame.Physics.Presentation.WiperMode Wipers;
    /// <summary>One-shot pulse: a single wiping cycle from rest, whatever <see cref="Wipers"/> says.</summary>
    public bool WiperSweep;
    /// <summary>Rear rain light on. Ignored by a vehicle without a <c>visual.rainLight</c> section; the AI and the ghosts leave it off.</summary>
    public bool RainLight;
    /// <summary>Cockpit settings chosen by the driver. Null fields keep the vehicle's defaults.</summary>
    public CockpitSelection Cockpit;
    /// <summary>Hold to request deployment of driver-controlled aerodynamic devices.</summary>
    public bool ActiveAeroRequested;
    /// <summary>Push-to-pass button, read on its rising edge. Ignored by a vehicle without an <c>engine.pushToPass</c> section.</summary>
    public bool PushToPass;
    /// <summary>Hybrid deployment, held. Ignored by a vehicle without an <c>engine.hybrid</c> section.</summary>
    public bool HybridDeploy;
    /// <summary>Hybrid regeneration paddle, 0 to 1. Ignored by a vehicle without an <c>engine.hybrid</c> section.</summary>
    public float HybridRegen;
    public bool DigitalClutch;
    /// <summary>An analog clutch pedal is present, including when its value is zero.</summary>
    public bool ManualClutch;
    /// <summary>The player directly operates the H gate and can synchronize the engine manually.</summary>
    public bool ManualGate;
    /// <summary>Requested gear: -1 reverse, 0 neutral, positive values forward.</summary>
    public int RequestedGear;
}
