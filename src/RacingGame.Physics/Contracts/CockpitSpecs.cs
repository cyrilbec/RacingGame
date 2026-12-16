namespace RacingGame.Physics.Contracts;

/// <summary>
/// Driver-adjustable level of an electronic aid: 0 is off, 1 to <see cref="Levels"/> is the intervention, a higher
/// level intervening earlier. The aid keeps the behaviour of its <c>driverAids</c> section at <see cref="DefaultLevel"/>;
/// the scales interpolate linearly from the lowest level to the default, then from the default to the highest.
/// </summary>
public sealed record AidLevelSpecs
{
    public int Levels { get; set; } = 12;
    public int DefaultLevel { get; set; } = 6;
    /// <summary>Multiplier of the target slip ratio at level 1 (more slip tolerated).</summary>
    public float SlipScaleAtLowest { get; set; } = 1.8f;
    /// <summary>Multiplier of the target slip ratio at the highest level (less slip tolerated).</summary>
    public float SlipScaleAtHighest { get; set; } = 0.6f;
    /// <summary>Multiplier of the release (ABS) or cut (TC) rate at level 1.</summary>
    public float RateScaleAtLowest { get; set; } = 0.5f;
    /// <summary>Multiplier of the release (ABS) or cut (TC) rate at the highest level.</summary>
    public float RateScaleAtHighest { get; set; } = 1.5f;

    internal bool IsValid => Levels is >= 1 and <= 32 && DefaultLevel >= 0 && DefaultLevel <= Levels &&
        SlipScaleAtLowest is > 0.1f and <= 5f && SlipScaleAtHighest is > 0.1f and <= 5f &&
        RateScaleAtLowest is > 0.05f and <= 10f && RateScaleAtHighest is > 0.05f and <= 10f;

    /// <summary>Level bounded to 0..Levels.</summary>
    public int Clamp(int level) => Math.Clamp(level, 0, Levels);

    public float SlipScale(int level) => Scale(level, SlipScaleAtLowest, SlipScaleAtHighest);
    public float RateScale(int level) => Scale(level, RateScaleAtLowest, RateScaleAtHighest);

    private float Scale(int level, float lowest, float highest)
    {
        level = Clamp(level);
        int reference = Math.Max(1, DefaultLevel);
        if (level <= 1 && reference > 1) return lowest;
        if (level <= reference)
            return reference == 1 ? 1f : lowest + (1f - lowest) * (level - 1) / (reference - 1);
        return Levels == reference ? 1f : 1f + (highest - 1f) * (level - reference) / (Levels - reference);
    }
}

/// <summary>Brake balance adjustable around the fixed front/rear torques of the vehicle (the default balance).</summary>
public sealed record BrakeBiasSpecs
{
    /// <summary>Lowest front-share offset from the default, in percentage points of the total brake torque.</summary>
    public float MinimumOffsetPercent { get; set; } = -6f;
    public float MaximumOffsetPercent { get; set; } = 6f;
    public float StepPercent { get; set; } = 0.5f;

    internal bool IsValid => MinimumOffsetPercent is >= -30f and <= 0f && MaximumOffsetPercent is >= 0f and <= 30f &&
        StepPercent is > 0.01f and <= 5f;

    public float Clamp(float offsetPercent) => float.IsFinite(offsetPercent)
        ? Math.Clamp(offsetPercent, MinimumOffsetPercent, MaximumOffsetPercent) : 0f;
}

/// <summary>An engine map changes the delivered torque, the throttle response and the fuel flow.</summary>
public sealed record EngineMapSpecs
{
    public string Name { get; set; } = "";
    /// <summary>Multiplier of the net engine torque.</summary>
    public float TorqueScale { get; set; } = 1f;
    /// <summary>Multiplier of the throttle exponent of the engine dynamics; above 1 softens the pedal.</summary>
    public float ThrottleExponentScale { get; set; } = 1f;
    /// <summary>Multiplier of the fuel flow.</summary>
    public float FuelFlowScale { get; set; } = 1f;

    internal bool IsValid => Name.Length <= 12 && TorqueScale is > 0.2f and <= 1.5f &&
        ThrottleExponentScale is > 0.3f and <= 3f && FuelFlowScale is > 0.2f and <= 2f;
}

/// <summary>
/// Throttle shape: level 0 is a linear pedal (a given pedal travel gives the same share of the torque); a higher
/// level blends in an S curve (butterfly-style): less torque change at the start and the end of the travel, more in the
/// middle. The blend grows linearly with the level up to a full S curve at <see cref="Levels"/>.
/// </summary>
public sealed record ThrottleShapeSpecs
{
    public int Levels { get; set; } = 10;
    /// <summary>Level at the start; 0 keeps the linear pedal of vehicles without this section.</summary>
    public int DefaultLevel { get; init; }

    internal bool IsValid => Levels is >= 1 and <= 32 && DefaultLevel >= 0 && DefaultLevel <= Levels;

    public int Clamp(int level) => Math.Clamp(level, 0, Levels);

    /// <summary>Pedal travel in 0..1 turned into the throttle demand at a level.</summary>
    public float Shape(float pedal, int level)
    {
        float t = Math.Clamp(pedal, 0f, 1f);
        float blend = Clamp(level) / (float)Levels;
        return blend == 0f ? t : t + (t * t * (3f - 2f * t) - t) * blend;
    }
}

/// <summary>Settings the driver changes from the cockpit. Every section is optional: an absent one is fixed.</summary>
public sealed record CockpitSpecs
{
    public AidLevelSpecs? Abs { get; init; }
    public AidLevelSpecs? TractionControl { get; init; }
    public BrakeBiasSpecs? BrakeBias { get; init; }
    public ThrottleShapeSpecs? ThrottleShape { get; init; }
    public EngineMapSpecs[]? EngineMaps { get; init; }
    /// <summary>Zero-based index of the map active at the start.</summary>
    public int DefaultEngineMap { get; init; }
    /// <summary>Default steering weight (force feedback, 0 to 1) of the vehicle; null keeps the control profile's own value.</summary>
    public float? SteeringWeight { get; init; }

    internal bool IsValid => (SteeringWeight is null || (float.IsFinite(SteeringWeight.Value) && SteeringWeight is >= 0f and <= 1f)) && (Abs?.IsValid ?? true) && (TractionControl?.IsValid ?? true) && (BrakeBias?.IsValid ?? true) && (ThrottleShape?.IsValid ?? true) &&
        (EngineMaps is null || (EngineMaps.Length is >= 1 and <= 8 && EngineMaps.All(map => map is { IsValid: true }) &&
            DefaultEngineMap >= 0 && DefaultEngineMap < EngineMaps.Length));
}

/// <summary>
/// The driver's choice of cockpit settings. A null field keeps the vehicle's default, so a default-constructed
/// selection reproduces the behaviour of a car without any adjustment.
/// </summary>
public struct CockpitSelection
{
    /// <summary>0 is off, then 1..levels.</summary>
    public int? AbsLevel;
    public int? TcLevel;
    /// <summary>Front brake share offset from the default, in percentage points.</summary>
    public float? BrakeBiasOffsetPercent;
    /// <summary>Throttle shape level, 0 for a linear pedal.</summary>
    public int? ThrottleLevel;
    /// <summary>Zero-based engine map.</summary>
    public int? EngineMap;
}
