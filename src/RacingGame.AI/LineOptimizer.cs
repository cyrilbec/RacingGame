namespace RacingGame.AI;

/// <summary>How <see cref="LineOptimizer"/> searches. The defaults suit a circuit sampled every 5 m.</summary>
public sealed record LineOptimizerOptions
{
    /// <summary>Steepest change of the lateral offset along the line, in metres per metre (0.25 is about 14 degrees to the road axis).
    /// It keeps the line drivable: no sideways jump the car could not follow.</summary>
    public float MaxOffsetSlope { get; init; } = .25f;
    /// <summary>Spacing of the coarsest control points, in nodes; halved down to one node.</summary>
    public int CoarsestStrideNodes { get; init; } = 16;
    /// <summary>Largest move tried at a control point, in metres; halved down to <see cref="MinStepMeters"/>.</summary>
    public float InitialStepMeters { get; init; } = 1f;
    public float MinStepMeters { get; init; } = .125f;
    /// <summary>Sweeps over the control points at one level and step before moving on.</summary>
    public int MaxPassesPerStep { get; init; } = 6;
    /// <summary>A move is kept only if it shortens the lap by more than this, in seconds.</summary>
    public float MinGainSeconds { get; init; } = 1e-4f;
    /// <summary>Distance kept from the corridor limits, in metres: the driver tracks its line with an error of a few decimetres, and a car
    /// that runs wide of a line touching the edge puts its outer tyres on grass. Where the corridor is narrower than twice this, the line is held on its middle.</summary>
    public float InsetMeters { get; init; } = .3f;
    /// <summary>Hard cap on speed-profile evaluations, which makes the search deterministic whatever the machine.</summary>
    public int MaxEvaluations { get; init; } = 400_000;
}

/// <summary>The line found, the lap time of its profile at the limit (pace one) and what it cost to find it.</summary>
public sealed record LineOptimization(RacingLine Line, float StartSeconds, float Seconds, int Evaluations);

/// <summary>
/// Looks for the line that minimises the lap time of the quasi-steady speed profile at the limit
/// (<see cref="SpeedProfile.LapSeconds"/> of <see cref="SpeedProfile.Compute(RacingLine, DriverCapability, float)"/> at pace one),
/// moving one lateral offset at a time inside the corridor. The search starts from the centred line and works from
/// coarse control points (80 m apart) to every node: a control point moves by a fixed step if that shortens the lap,
/// and the nodes between control points follow by linear interpolation, so a long bend converges as well as a chicane.
/// The change of offset between nodes is bounded by <see cref="LineOptimizerOptions.MaxOffsetSlope"/>. On an open course
/// the first node stays on the road axis, where the car is placed. The search is deterministic (fixed order, no random
/// number, no clock).
/// </summary>
public static class LineOptimizer
{
    public static LineOptimization Optimize(DrivableCorridor corridor, DriverCapability capability, LineOptimizerOptions? options = null)
    {
        options ??= new LineOptimizerOptions();
        int count = corridor.Count;
        float spacing = corridor.SpacingMeters;
        float maxStep = options.MaxOffsetSlope * spacing;
        float[] offset = new float[count];
        float[] low = new float[count], high = new float[count];
        for (int i = 0; i < count; i++)
        {
            float lower = corridor.LowerOffset(i), upper = corridor.UpperOffset(i), middle = (lower + upper) / 2;
            low[i] = MathF.Min(lower + options.InsetMeters, middle);
            high[i] = MathF.Max(upper - options.InsetMeters, middle);
            offset[i] = Math.Clamp(0f, low[i], high[i]);
        }
        int evaluations = 0;

        float Seconds()
        {
            evaluations++;
            RacingLine line = new(corridor, offset);
            return SpeedProfile.LapSeconds(corridor, SpeedProfile.Compute(line, capability, 1f));
        }

        float best = Seconds(), start = best;
        int firstKnot = corridor.IsLoop ? 0 : 1; // an open course keeps node zero where the car stands
        float[] saved = new float[count];
        for (int stride = Math.Max(1, options.CoarsestStrideNodes); stride >= 1 && evaluations < options.MaxEvaluations; stride /= 2)
        {
            List<int> knots = [];
            for (int i = 0; i < count; i += stride) knots.Add(i);
            if (!corridor.IsLoop && knots[^1] != count - 1) knots.Add(count - 1);
            if (knots.Count < 3) { if (stride == 1) break; continue; }
            for (float step = options.InitialStepMeters; step >= options.MinStepMeters - 1e-6f; step *= .5f)
                for (int pass = 0; pass < options.MaxPassesPerStep && evaluations < options.MaxEvaluations; pass++)
                {
                    bool moved = false;
                    for (int k = firstKnot; k < knots.Count && evaluations < options.MaxEvaluations; k++)
                    {
                        int node = knots[k];
                        int previous = corridor.IsLoop ? knots[(k + knots.Count - 1) % knots.Count] : knots[k - 1];
                        int next = corridor.IsLoop ? knots[(k + 1) % knots.Count] : (k + 1 < knots.Count ? knots[k + 1] : node);
                        // Nodes strictly between the neighbouring control points, in line order.
                        int before = corridor.IsLoop ? (node - previous + count) % count : node - previous;
                        int after = corridor.IsLoop ? (next - node + count) % count : next - node;
                        float original = offset[node];
                        float bestOffset = original;
                        int window = after == 0 ? before : before + after - 1; // the last control point of an open course has no right-hand side
                        for (int w = 0; w < window; w++) saved[w] = offset[corridor.Index(node - before + 1 + w)];
                        foreach (float trial in (ReadOnlySpan<float>)[original + step, original - step])
                        {
                            float bounded = Math.Clamp(trial, low[node], high[node]);
                            if (bounded == original) continue;
                            if (Reshape(corridor, offset, low, high, node, before, after, bounded, maxStep, previous, next))
                            {
                                float seconds = Seconds();
                                if (seconds < best - options.MinGainSeconds)
                                {
                                    best = seconds;
                                    bestOffset = bounded;
                                    moved = true;
                                }
                            }
                            for (int w = 0; w < window; w++) offset[corridor.Index(node - before + 1 + w)] = saved[w];
                        }
                        if (bestOffset != original)
                            Reshape(corridor, offset, low, high, node, before, after, bestOffset, maxStep, previous, next);
                    }
                    if (!moved) break;
                }
            if (stride == 1) break;
        }
        return new LineOptimization(new RacingLine(corridor, offset), start, best, evaluations);
    }

    /// <summary>
    /// Sets a control point and re-interpolates the nodes up to its two neighbours (which keep their offsets), clamped to
    /// the corridor. Returns false, leaving the offsets in an undefined state for the caller to restore, when the
    /// result changes faster than the allowed slope.
    /// </summary>
    private static bool Reshape(DrivableCorridor corridor, float[] offset, float[] low, float[] high, int node, int before, int after, float value, float maxStep,
        int previous, int next)
    {
        offset[node] = value;
        float from = offset[previous], to = offset[next];
        // Left of the control point: nodes previous+1 .. node-1.
        for (int j = 1; j < before; j++)
        {
            int i = corridor.Index(previous + j);
            offset[i] = Math.Clamp(float.Lerp(from, value, j / (float)before), low[i], high[i]);
        }
        // Right of it: nodes node+1 .. next-1.
        for (int j = 1; j < after; j++)
        {
            int i = corridor.Index(node + j);
            offset[i] = Math.Clamp(float.Lerp(value, to, j / (float)after), low[i], high[i]);
        }
        int start = corridor.Index(previous), count = before + after;
        for (int j = 0; j < count; j++)
        {
            int a = corridor.Index(start + j), b = corridor.Index(start + j + 1);
            if (MathF.Abs(offset[b] - offset[a]) > maxStep + 1e-4f) return false;
        }
        return true;
    }
}
