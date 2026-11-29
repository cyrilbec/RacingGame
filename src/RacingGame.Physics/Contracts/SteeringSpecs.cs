namespace RacingGame.Physics.Contracts;

/// <summary>Rigid front steering linkage and steering-column parameters.</summary>
public readonly record struct SteeringSpecs
{
    public SteeringSpecs() { }

    public SteeringWheelGeometry Front { get; init; } = new();
    public SteeringWheelGeometry? FrontLeft { get; init; }
    public SteeringWheelGeometry? FrontRight { get; init; }
    public float AckermannFraction { get; init; } = 1f;
    /// <summary>Inertia, friction, damping and rack stop of the steering system, applied by the force feedback processor.</summary>
    public SteeringSystemSpecs System { get; init; } = new();
    // The synthetic cues (front saturation, rear breakaway, slip vibration, ABS pulses, road share) were removed in plan 07 (prompt 06).
    [global::System.Text.Json.Serialization.JsonPropertyName("cues")]
    public global::System.Text.Json.JsonElement? RemovedCues { get; init; }
    // The assistance imitation and the column friction were removed: the column is a pure aligning torque.
    // These members only exist to report a clear error when an old manifest still carries the keys.
    [global::System.Text.Json.Serialization.JsonPropertyName("roadTorqueRetention")]
    public float? RemovedRoadTorqueRetention { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("columnFrictionNm")]
    public float? RemovedColumnFrictionNm { get; init; }
    public float StaticTwistStiffnessNmPerRad { get; init; }
    public float StaticTwistFrictionRadiusMeters { get; init; }

    /// <summary>True when the pivot geometry and the Ackermann fraction keep their defaults: with a rack (<c>kinematics</c> on the
    /// front axle) the tables replace them, so any other value would count twice.</summary>
    internal bool HasNoPivotGeometry => Front == new SteeringWheelGeometry() && FrontLeft is null && FrontRight is null &&
        AckermannFraction == 1f;

    internal SteeringWheelGeometry GetWheel(int wheel) => (wheel == 0 ? FrontLeft : FrontRight) ?? Front;

    internal bool IsValid(float travelMeters, float radiusMeters) => AckermannFraction is >= 0f and <= 1f && System.IsValid &&
        StaticTwistStiffnessNmPerRad is >= 0f and <= 5000f &&
        StaticTwistFrictionRadiusMeters >= 0f && StaticTwistFrictionRadiusMeters <= radiusMeters &&
        Front.IsValid(travelMeters) && (FrontLeft?.IsValid(travelMeters) ?? true) &&
        (FrontRight?.IsValid(travelMeters) ?? true);
}

/// <summary>Positive caster tilts the pivot top rearward, kingpin inclination tilts it inward,
/// scrub is positive when the tire center is outboard of the pivot at nominal ground height,
/// positive toe is inward and positive camber tilts the top outward. Slopes use compression
/// relative to nominal static ride height.</summary>
public readonly record struct SteeringWheelGeometry
{
    public SteeringWheelGeometry() { }

    public float CasterRadians { get; init; }
    public float KingpinInclinationRadians { get; init; }
    public float ScrubRadiusMeters { get; init; }
    public float CamberRadians { get; init; }
    public float CamberGainRadiansPerMeter { get; init; }
    public float ToeRadians { get; init; }
    public float ToeGainRadiansPerMeter { get; init; }
    public float MaxPivotAngleRadians { get; init; } = 0.85f;
    public float Leverage { get; init; } = 1f;
    public float LeverageGainPerMeter { get; init; }

    internal bool IsValid(float travelMeters) => CasterRadians is >= -0.35f and <= 0.35f &&
        KingpinInclinationRadians is >= 0f and <= 0.35f && ScrubRadiusMeters is >= -0.20f and <= 0.20f &&
        MathF.Abs(CamberRadians) + MathF.Abs(CamberGainRadiansPerMeter) * travelMeters <= 0.35f &&
        MathF.Abs(ToeRadians) + MathF.Abs(ToeGainRadiansPerMeter) * travelMeters <= 0.18f &&
        MaxPivotAngleRadians is > 0f and <= 1.2f &&
        Leverage - MathF.Abs(LeverageGainPerMeter) * travelMeters >= 0.25f &&
        Leverage + MathF.Abs(LeverageGainPerMeter) * travelMeters <= 2f;
}
