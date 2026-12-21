namespace RacingGame.AI;

/// <summary>
/// Quasi-steady target speed at every node of a <see cref="RacingLine"/>: the cornering limit, then braking
/// propagated backwards and acceleration forwards, each within the grip left once the cornering load is paid
/// (friction ellipse). A loop is closed on itself; an open course starts from rest and may leave at its cap.
/// </summary>
public static class SpeedProfile
{
    /// <summary>Share of the measured braking capability the learned drivers ask for (plan 141, prompt 01). At the full capability the front axle is saturated
    /// by the brakes and has no grip left to steer: a car braking from 190 km/h for Sebring's hairpins leaves its line (0.90 is not enough, 0.85 holds).</summary>
    public const float RobustBrakeFraction = .85f;

    /// <param name="pace">Fraction of the cornering limit the driver asks for, in (0, 1].</param>
    public static float[] Compute(RacingLine line, DriverCapability capability, float pace = 1f) =>
        Compute(line, capability, pace, null);

    /// <summary>
    /// As <see cref="Compute(RacingLine, DriverCapability, float)"/>, with a coefficient per node on the cornering limit
    /// (learned by the optimal-lap search; may exceed one where the car has margin). Null leaves every node at one.
    /// </summary>
    /// <param name="brakeFraction">Share of the measured braking capability the profile asks for, in (0, 1]; one (default) is the historical profile,
    /// at the limit of what the car did on a straight road. Below one the driver keeps lateral grip in reserve while it brakes.</param>
    public static float[] Compute(RacingLine line, DriverCapability capability, float pace, IReadOnlyList<float>? nodeScale, float brakeFraction = 1f)
    {
        float[] speeds = new float[line.Corridor.Count];
        Fill(speeds, line, capability, pace, nodeScale, null, null, brakeFraction);
        return speeds;
    }

    /// <summary>
    /// As <see cref="Compute(RacingLine, DriverCapability, float, IReadOnlyList{float}?)"/> into a caller-owned array, with the
    /// grip left on a wet track: <paramref name="grip"/> scales the cornering, drive and brake limits of every node (one is dry),
    /// <paramref name="speedCap"/> caps the node speed (aquaplaning). Either may be null; with both null the result is the dry profile.
    /// Allocates nothing for a loop or an open course.
    /// </summary>
    public static void Fill(float[] speeds, RacingLine line, DriverCapability capability, float pace,
        IReadOnlyList<float>? nodeScale, IReadOnlyList<float>? grip, IReadOnlyList<float>? speedCap, float brakeFraction = 1f)
    {
        DrivableCorridor corridor = line.Corridor;
        int count = corridor.Count;
        if (nodeScale is not null && nodeScale.Count != count)
            throw new ArgumentException("The speed coefficients need one value per corridor node.", nameof(nodeScale));
        if ((grip is not null && grip.Count != count) || (speedCap is not null && speedCap.Count != count) || speeds.Length != count)
            throw new ArgumentException("The wet-grip data and the result need one value per corridor node.", nameof(grip));
        if (!(pace > 0 && pace <= 1)) throw new ArgumentOutOfRangeException(nameof(pace), "Pace must be in (0, 1].");
        if (!(brakeFraction > 0 && brakeFraction <= 1)) throw new ArgumentOutOfRangeException(nameof(brakeFraction), "The brake fraction must be in (0, 1].");
        float spacing = corridor.SpacingMeters, g = DriverCapability.Gravity;
        // Drive force is limited by the tyres only where the dry table is: its peak is the traction limit on a dry road.
        float tractionPeak = 0f;
        for (int i = 0; i < capability.AccelerationMps2.Count; i++) tractionPeak = MathF.Max(tractionPeak, capability.AccelerationMps2[i]);
        float Drive(int i, float v) => grip is null ? capability.Acceleration(v) : MathF.Min(capability.Acceleration(v), grip[i] * tractionPeak);
        for (int i = 0; i < count; i++)
        {
            float k = MathF.Abs(line.Curvature[i]), f = grip?[i] ?? 1f;
            float denominator = k - capability.LateralPerSpeedSqG * f * g;
            float limit = denominator <= 1e-6f ? capability.MaxSpeedMps
                : MathF.Sqrt(capability.LateralBaseG * f * g / denominator);
            speeds[i] = MathF.Min(capability.MaxSpeedMps, limit) * pace * (nodeScale?[i] ?? 1f);
            if (speedCap is not null) speeds[i] = MathF.Min(speeds[i], speedCap[i]);
        }

        float Ellipse(int i, float v)
        {
            float use = v * v * MathF.Abs(line.Curvature[i]) / (capability.LateralMps2(v) * (grip?[i] ?? 1f));
            return MathF.Sqrt(MathF.Max(.06f, 1 - use * use));
        }

        void Brake(float[] v, int i, int next) =>
            v[i] = MathF.Min(v[i], MathF.Sqrt(MathF.Max(1f, v[next] * v[next] + 2 * spacing *
                (capability.Deceleration(v[next]) * brakeFraction * (grip?[next] ?? 1f) * Ellipse(next, v[next]) + g * corridor.Grade(next)))));

        void Accelerate(float[] v, int i, int next) =>
            v[next] = MathF.Min(v[next], MathF.Sqrt(MathF.Max(1f, v[i] * v[i] + 2 * spacing *
                (Drive(i, v[i]) * Ellipse(i, v[i]) - g * corridor.Grade(i)))));

        if (corridor.IsLoop)
        {
            // Two turns around the loop let the constraint settle across the closing node.
            for (int n = 2 * count; n > 0; n--) Brake(speeds, corridor.Index(n - 1), corridor.Index(n));
            for (int n = 0; n < 2 * count; n++) Accelerate(speeds, corridor.Index(n), corridor.Index(n + 1));
        }
        else
        {
            for (int i = count - 2; i >= 0; i--) Brake(speeds, i, i + 1);
            speeds[0] = MathF.Min(speeds[0], 3f);
            for (int i = 0; i < count - 1; i++) Accelerate(speeds, i, i + 1);
        }
    }

    /// <summary>Time to cover the line at the given node speeds, in seconds (trapezoidal between nodes).</summary>
    public static float LapSeconds(DrivableCorridor corridor, IReadOnlyList<float> speeds)
    {
        int segments = corridor.IsLoop ? corridor.Count : corridor.Count - 1;
        double t = 0;
        for (int i = 0; i < segments; i++)
            t += 2 * corridor.SpacingMeters / (speeds[i] + speeds[corridor.Index(i + 1)]);
        return (float)t;
    }
}
