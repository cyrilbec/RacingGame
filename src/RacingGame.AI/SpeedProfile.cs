namespace RacingGame.AI;

/// <summary>
/// Quasi-steady target speed at every node of a <see cref="RacingLine"/>: the cornering limit, then braking
/// propagated backwards and acceleration forwards, each within the grip left once the cornering load is paid
/// (friction ellipse). A loop is closed on itself; an open course starts from rest and may leave at its cap.
/// </summary>
public static class SpeedProfile
{
    /// <param name="pace">Fraction of the cornering limit the driver asks for, in (0, 1].</param>
    public static float[] Compute(RacingLine line, DriverCapability capability, float pace = 1f) =>
        Compute(line, capability, pace, null);

    /// <summary>
    /// As <see cref="Compute(RacingLine, DriverCapability, float)"/>, with a coefficient per node on the cornering limit
    /// (learned by the optimal-lap search; may exceed one where the car has margin). Null leaves every node at one.
    /// </summary>
    public static float[] Compute(RacingLine line, DriverCapability capability, float pace, IReadOnlyList<float>? nodeScale)
    {
        if (nodeScale is not null && nodeScale.Count != line.Corridor.Count)
            throw new ArgumentException("The speed coefficients need one value per corridor node.", nameof(nodeScale));
        if (!(pace > 0 && pace <= 1)) throw new ArgumentOutOfRangeException(nameof(pace), "Pace must be in (0, 1].");
        DrivableCorridor corridor = line.Corridor;
        int count = corridor.Count;
        float spacing = corridor.SpacingMeters, g = DriverCapability.Gravity;
        float[] cap = new float[count];
        for (int i = 0; i < count; i++)
        {
            float k = MathF.Abs(line.Curvature[i]);
            float denominator = k - capability.LateralPerSpeedSqG * g;
            float limit = denominator <= 1e-6f ? capability.MaxSpeedMps
                : MathF.Sqrt(capability.LateralBaseG * g / denominator);
            cap[i] = MathF.Min(capability.MaxSpeedMps, limit) * pace * (nodeScale?[i] ?? 1f);
        }

        float Ellipse(int i, float v)
        {
            float use = v * v * MathF.Abs(line.Curvature[i]) / capability.LateralMps2(v);
            return MathF.Sqrt(MathF.Max(.06f, 1 - use * use));
        }

        void Brake(float[] v, int i, int next) =>
            v[i] = MathF.Min(v[i], MathF.Sqrt(MathF.Max(1f, v[next] * v[next] + 2 * spacing *
                (capability.Deceleration(v[next]) * Ellipse(next, v[next]) + g * corridor.Grade(next)))));

        void Accelerate(float[] v, int i, int next) =>
            v[next] = MathF.Min(v[next], MathF.Sqrt(MathF.Max(1f, v[i] * v[i] + 2 * spacing *
                (capability.Acceleration(v[i]) * Ellipse(i, v[i]) - g * corridor.Grade(i)))));

        float[] speeds = (float[])cap.Clone();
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
        return speeds;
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
