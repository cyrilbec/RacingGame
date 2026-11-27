namespace RacingGame.Physics.Contracts;

/// <summary>Rigid front steering linkage and steering-column parameters.</summary>
public readonly record struct SteeringSpecs
{
    public SteeringSpecs() { }

    public SteeringWheelGeometry Front { get; init; } = new();
    public SteeringWheelGeometry? FrontLeft { get; init; }
    public SteeringWheelGeometry? FrontRight { get; init; }
    public float AckermannFraction { get; init; } = 1f;
    /// <summary>Thresholds and scales of the force feedback cues (front saturation, rear breakaway, slip vibration).</summary>
    public SteeringCueSpecs Cues { get; init; } = new();
    /// <summary>Inertia, friction, damping and rack stop of the steering system, applied by the force feedback processor.</summary>
    public SteeringSystemSpecs System { get; init; } = new();
    // The assistance imitation and the column friction were removed: the column is a pure aligning torque.
    // These members only exist to report a clear error when an old manifest still carries the keys.
    [global::System.Text.Json.Serialization.JsonPropertyName("roadTorqueRetention")]
    public float? RemovedRoadTorqueRetention { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("columnFrictionNm")]
    public float? RemovedColumnFrictionNm { get; init; }
    public float StaticTwistStiffnessNmPerRad { get; init; }
    public float StaticTwistFrictionRadiusMeters { get; init; }

    internal SteeringWheelGeometry GetWheel(int wheel) => (wheel == 0 ? FrontLeft : FrontRight) ?? Front;

    internal bool IsValid(float travelMeters, float radiusMeters) => AckermannFraction is >= 0f and <= 1f && Cues.IsValid && System.IsValid &&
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

/// <summary>
/// Cues published next to the aligning torque. Every field is optional in the manifest (<c>physics.steering.cues</c>).
/// Torques are at the steering wheel, in N·m, before the processor weight and gains.
/// </summary>
public readonly record struct SteeringCueSpecs
{
    public SteeringCueSpecs() { }

    /// <summary>Front grip utilization (0–1) where the extra lightening starts. Default 0.75.</summary>
    public float FrontSaturationStart { get; init; } = 0.75f;
    /// <summary>Front grip utilization (0–1) where the extra lightening is complete. Default 1.</summary>
    public float FrontSaturationFull { get; init; } = 1f;
    /// <summary>Rear slip angle rise, in radians, ignored by the rear breakaway cue. Default 0.0052 (0.3°).</summary>
    public float RearSlipDeadbandRadians { get; init; } = 0.0052f;
    /// <summary>Rear slip angle rise, in radians, at which the cue (linear from the dead band) reaches its full torque. Default 0.07 (4°).</summary>
    public float RearSlipFullRadians { get; init; } = 0.07f;
    /// <summary>Counter-steer pull at full rear breakaway, in N·m. Default 30.</summary>
    public float RearSlipTorqueNm { get; init; } = 30f;
    /// <summary>Time constant of the rear slip reference, in seconds (the "steady state" it is compared with). Default 0.35.</summary>
    public float RearSlipReferenceSeconds { get; init; } = 0.35f;
    /// <summary>Longitudinal slip ratio beyond which the tire is saturated and the vibration starts. Default 0.12.</summary>
    public float LongitudinalSlipThreshold { get; init; } = 0.12f;
    /// <summary>Slip ratio beyond the threshold giving the full vibration amplitude. Default 0.2.</summary>
    public float LongitudinalSlipSpan { get; init; } = 0.2f;
    /// <summary>Vibration amplitude (peak) at full activation, in N·m. Default 4.</summary>
    public float LongitudinalVibrationNm { get; init; } = 4f;
    /// <summary>Vibration frequency, in hertz. Default 32.</summary>
    public float LongitudinalVibrationHertz { get; init; } = 32f;
    /// <summary>
    /// ABS modulator pulse amplitude at the steering wheel for a full release (depth 1), in N·m. Each front dump start
    /// emits one sine period scaled by the depth of the previous release. Default 2.
    /// </summary>
    public float AbsPulseNm { get; init; } = 7f;
    /// <summary>ABS modulator pulse frequency, in hertz (one period per pulse). Default 40.</summary>
    public float AbsPulseHertz { get; init; } = 40f;
    /// <summary>Corner frequency separating alignment (below) from road relief (above), in hertz. Default 4.</summary>
    public float RoadCornerHertz { get; init; } = 4f;
    /// <summary>Share of the front longitudinal-force pivot moment added to the road relief signal (high band), 0 to 1. Default 0.</summary>
    public float RoadLongitudinalShare { get; init; }
    /// <summary>
    /// Gain, 0 to 200, on the front tyre flat-spot share of the vertical-load moment in the road relief signal (the load removed by
    /// the deflection deficit); the other road sources are unchanged. Default 1 (no change).
    /// </summary>
    public float RoadFlatSpotGain { get; init; } = 1f;
    /// <summary>
    /// Share, 0 to 1, of the synthetic front-saturation component (lightening proportional to the aligning torque near the grip limit)
    /// removed from the published <c>FrontSaturationNm</c>: 0 = unchanged (default, bit for bit), 1 = the front lightening comes only from the
    /// physical aligning torque (pneumatic trail collapse). The <c>FrontSaturation01</c> activation index is not affected.
    /// </summary>
    public float FrontSaturationPhysicalShare { get; init; }
    /// <summary>
    /// Share, 0 to 1, of the synthetic rear-breakaway pull (<c>RearSlipNm</c>) removed: 0 = unchanged (default, bit for bit), 1 = no synthetic
    /// counter-steer pull, the wheel only follows the physical aligning torque. <c>RearSlipActivation01</c> (which releases the damping) is not affected.
    /// </summary>
    public float RearSlipPhysicalShare { get; init; }

    internal bool IsValid => FrontSaturationStart is >= 0f and < 1f && FrontSaturationFull > FrontSaturationStart &&
        FrontSaturationFull <= 2f && RearSlipDeadbandRadians is >= 0f and <= 0.2f &&
        RearSlipFullRadians > RearSlipDeadbandRadians && RearSlipFullRadians <= 0.5f &&
        RearSlipTorqueNm is >= 0f and <= 200f && RearSlipReferenceSeconds is >= 0.02f and <= 5f &&
        LongitudinalSlipThreshold is > 0f and <= 1f && LongitudinalSlipSpan is > 0f and <= 2f &&
        LongitudinalVibrationNm is >= 0f and <= 50f && LongitudinalVibrationHertz is >= 5f and <= 150f &&
        AbsPulseNm is >= 0f and <= 12f && AbsPulseHertz is >= 10f and <= 150f &&
        RoadCornerHertz is >= 0.5f and <= 50f && RoadLongitudinalShare is >= 0f and <= 1f &&
        RoadFlatSpotGain is >= 0f and <= 200f && FrontSaturationPhysicalShare is >= 0f and <= 1f && RearSlipPhysicalShare is >= 0f and <= 1f;
}
