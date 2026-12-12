namespace RacingGame.Session.Driving;

public enum TransmissionMode { Automatic, Sequential, HPattern }

public readonly record struct DriverControlSettings(
    TransmissionMode Mode, bool ManualClutch = false, bool LegacyKeyboardReverse = false,
    float WheelRotationRangeDegrees = 900f);

public enum HPatternStatus { None, Conflict, AwaitingConfirmation }

/// <summary>
/// Current input levels independently of their origin. Steering is in [-1, 1], positive left.
/// Pedals and handbrake are in [0, 1], with 1 representing a disengaged clutch.
/// </summary>
public readonly record struct NormalizedDrivingControls
{
    public bool Enabled { get; init; }
    public float Steering { get; init; }
    public float Throttle { get; init; }
    public float Brake { get; init; }
    public float Clutch { get; init; }
    public bool RestartEngine { get; init; }
    public bool ActiveAeroRequested { get; init; }
    /// <summary>The pit-lane limiter is on. The toggle is held by the controls host; the driver only forwards it.</summary>
    public bool PitLimiter { get; init; }
    /// <summary>Wiper stalk position, held by the controls host and forwarded as is.</summary>
    public RacingGame.Physics.Presentation.WiperMode Wipers { get; init; }
    /// <summary>One-shot wiper sweep requested this frame; the driver latches it until the next command.</summary>
    public bool WiperSweep { get; init; }
    /// <summary>Rear rain light on, held by the controls host and forwarded as is.</summary>
    public bool RainLight { get; init; }
    /// <summary>Push-to-pass button level; the powertrain reads its rising edge (plan 112).</summary>
    public bool PushToPass { get; init; }
    /// <summary>Hybrid deployment held (plan 112).</summary>
    public bool HybridDeploy { get; init; }
    /// <summary>Hybrid regeneration paddle in [0, 1] (plan 112).</summary>
    public float HybridRegen { get; init; }
    /// <summary>ABS, TC, brake bias and engine map chosen in the cockpit, held by the controls host and forwarded as is.</summary>
    public RacingGame.Physics.Contracts.CockpitSelection Cockpit { get; init; }
    public float Handbrake { get; init; }

    // A channel without a usable axis remains digital during ramp-down. An axis resumed after
    // a digital override takes effect directly with the next update.
    public bool DigitalSteering { get; init; }
    public bool DigitalThrottle { get; init; }
    public bool DigitalBrake { get; init; }
    public bool DigitalClutch { get; init; }

    /// <summary>The current maintained H position, or null when there is no maintained position.</summary>
    public int? HeldGear { get; init; }
    public HPatternStatus HStatus { get; init; }
}

public enum GearRequestKind { ShiftUp, ShiftDown, Neutral, Reverse, SelectGear }

/// <summary>An input edge. Reverse toggles direction in automatic mode and requests reverse in manual.</summary>
public readonly record struct GearRequest(GearRequestKind Kind, int Gear = 0);

public enum ShiftRefusal
{
    None, UnavailableGear, ShiftCooldown, ReverseSpeed, ReverseThrottle,
    ConflictingGates, AwaitingConfirmation, InputOverflow, ClutchOrRevMatch, Overrev
}

/// <summary>The latest demand and the command sent to the solver. The solver reports the actual gear.</summary>
public readonly record struct TransmissionState(int? RequestedGear, int CommandedGear, ShiftRefusal Refusal);
