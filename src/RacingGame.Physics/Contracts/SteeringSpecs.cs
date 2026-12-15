namespace RacingGame.Physics.Contracts;

/// <summary>Rigid front steering linkage and steering-column parameters.</summary>
public record struct SteeringSpecs
{
    public SteeringSpecs() { }

    public SteeringWheelGeometry Front { get; set; } = new();
    public SteeringWheelGeometry? FrontLeft { get; init; }
    public SteeringWheelGeometry? FrontRight { get; init; }
    public float AckermannFraction { get; set; } = 1f;
    /// <summary>Inertia, friction, damping and rack stop of the steering system, applied by the force feedback processor.</summary>
    public SteeringSystemSpecs System { get; set; } = new();
    // No synthetic cue: the key is read only so that the loader can refuse a manifest that still carries it.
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
    /// <summary>Power-assist curve (<c>physics.steering.assist</c>); null = unassisted, the torque at the steering wheel is the column torque.
    /// Internal: outside the public fingerprint of the manifests.</summary>
    [global::System.Text.Json.Serialization.JsonInclude] internal SteeringAssistSpecs? Assist { get; init; }

    /// <summary>True when the pivot geometry and the Ackermann fraction keep their defaults: with a rack (<c>kinematics</c> on the
    /// front axle) the tables replace them, so any other value would count twice.</summary>
    internal bool HasNoPivotGeometry => Front == new SteeringWheelGeometry() && FrontLeft is null && FrontRight is null &&
        AckermannFraction == 1f;

    internal SteeringWheelGeometry GetWheel(int wheel) => (wheel == 0 ? FrontLeft : FrontRight) ?? Front;

    internal bool IsValid(float travelMeters, float radiusMeters) => AckermannFraction is >= 0f and <= 1f && System.IsValid &&
        StaticTwistStiffnessNmPerRad is >= 0f and <= 5000f && (Assist?.IsValid ?? true) &&
        StaticTwistFrictionRadiusMeters >= 0f && StaticTwistFrictionRadiusMeters <= radiusMeters &&
        Front.IsValid(travelMeters) && (FrontLeft?.IsValid(travelMeters) ?? true) &&
        (FrontRight?.IsValid(travelMeters) ?? true);
}

/// <summary>
/// Power-assist curve of the steering, as seen from the torsion bar: the column torque <c>T_col</c> is shared between the bar and the assistance,
/// <c>T_col = T_bar + A(T_bar)</c>, with <c>A</c> odd and piecewise linear (slope <see cref="LowSlope"/> up to <see cref="KneeNm"/>, then
/// <see cref="HighSlope"/>). The driver feels <c>T_bar</c>. Both slopes are non-negative so that the relation stays invertible.
/// </summary>
internal readonly record struct SteeringAssistSpecs(float KneeNm, float LowSlope, float HighSlope)
{
    internal bool IsValid => float.IsFinite(KneeNm) && KneeNm >= 0f && KneeNm <= 100f &&
        float.IsFinite(LowSlope) && LowSlope >= 0f && LowSlope <= 20f &&
        float.IsFinite(HighSlope) && HighSlope >= 0f && HighSlope <= 20f;
}

/// <summary>Positive caster tilts the pivot top rearward, kingpin inclination tilts it inward,
/// scrub is positive when the tire center is outboard of the pivot at nominal ground height,
/// positive toe is inward and positive camber tilts the top outward. Slopes use compression
/// relative to nominal static ride height.</summary>
public record struct SteeringWheelGeometry
{
    public SteeringWheelGeometry() { }

    public float CasterRadians { get; init; }
    public float KingpinInclinationRadians { get; init; }
    public float ScrubRadiusMeters { get; init; }
    public float CamberRadians { get; init; }
    public float CamberGainRadiansPerMeter { get; init; }
    public float ToeRadians { get; init; }
    public float ToeGainRadiansPerMeter { get; init; }
    public float MaxPivotAngleRadians { get; set; } = 0.85f;
    public float Leverage { get; set; } = 1f;
    public float LeverageGainPerMeter { get; init; }

    internal bool IsValid(float travelMeters) => CasterRadians is >= -0.35f and <= 0.35f &&
        KingpinInclinationRadians is >= 0f and <= 0.35f && ScrubRadiusMeters is >= -0.20f and <= 0.20f &&
        MathF.Abs(CamberRadians) + MathF.Abs(CamberGainRadiansPerMeter) * travelMeters <= 0.35f &&
        MathF.Abs(ToeRadians) + MathF.Abs(ToeGainRadiansPerMeter) * travelMeters <= 0.18f &&
        MaxPivotAngleRadians is > 0f and <= 1.2f &&
        Leverage - MathF.Abs(LeverageGainPerMeter) * travelMeters >= 0.25f &&
        Leverage + MathF.Abs(LeverageGainPerMeter) * travelMeters <= 2f;
}
