namespace RacingGame.AI;

/// <summary>
/// What a vehicle can do on dry tarmac, as the quasi-steady speed profile needs it: acceleration and braking by speed
/// (tables in <see cref="BinMps"/> bins), cornering grip with its aerodynamic growth, and top speed. Measured on the
/// real solver (see the headless <c>CalibrationScenarios.MeasureEnvelope</c>); the AI module never guesses it from
/// the vehicle specs.
/// </summary>
public sealed record DriverCapability
{
    public const float Gravity = 9.80665f;
    public const float BinMps = 2f;

    public IReadOnlyList<float> AccelerationMps2 { get; }
    public IReadOnlyList<float> DecelerationMps2 { get; }
    /// <summary>Lateral grip at zero speed, in g.</summary>
    public float LateralBaseG { get; }
    /// <summary>Growth of the lateral grip with the square of the speed (downforce), in g per (m/s)².</summary>
    public float LateralPerSpeedSqG { get; }
    public float MaxSpeedMps { get; }

    public DriverCapability(IReadOnlyList<float> accelerationMps2, IReadOnlyList<float> decelerationMps2,
        float lateralBaseG, float lateralPerSpeedSqG, float maxSpeedMps)
    {
        if (accelerationMps2.Count < 2 || decelerationMps2.Count < 2 ||
            accelerationMps2.Concat(decelerationMps2).Any(v => !(v > 0) || !float.IsFinite(v)))
            throw new ArgumentException("Acceleration and braking tables need at least two positive, finite entries.");
        if (!(lateralBaseG > 0) || !float.IsFinite(lateralPerSpeedSqG) || !(maxSpeedMps > 1) || !float.IsFinite(maxSpeedMps))
            throw new ArgumentException("Lateral grip must be positive, its growth finite, and the top speed above 1 m/s.");
        AccelerationMps2 = [.. accelerationMps2];
        DecelerationMps2 = [.. decelerationMps2];
        LateralBaseG = lateralBaseG;
        LateralPerSpeedSqG = lateralPerSpeedSqG;
        MaxSpeedMps = maxSpeedMps;
    }

    public float Acceleration(float speedMps) => Lookup(AccelerationMps2, speedMps);
    public float Deceleration(float speedMps) => Lookup(DecelerationMps2, speedMps);
    public float LateralMps2(float speedMps) => (LateralBaseG + LateralPerSpeedSqG * speedMps * speedMps) * Gravity;

    private static float Lookup(IReadOnlyList<float> table, float speedMps)
    {
        float x = Math.Clamp(speedMps / BinMps, 0f, table.Count - 1.001f);
        int i = (int)x;
        return float.Lerp(table[i], table[i + 1], x - i);
    }
}
