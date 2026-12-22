namespace RacingGame.AI.Limit;

/// <summary>Shares of the measured envelope a driver asks for, one being the limit held on the bench.</summary>
/// <param name="Brake">Braking on a straight road.</param>
/// <param name="Trail">Braking left while the car turns at its limit; <paramref name="Brake"/> goes to it with the lateral acceleration.</param>
public readonly record struct LimitUse(float Lateral, float Brake, float Drive, float Trail)
{
    public LimitUse(float lateral, float brake, float drive) : this(lateral, brake, drive, brake) { }

    public static readonly LimitUse Full = new(1f, 1f, 1f);
}

/// <summary>
/// Quasi-steady speed along a closed line over a measured <see cref="LimitEnvelope"/>: cornering limit at each station, braking propagated backwards and
/// drive forwards, each within what the envelope leaves at the lateral acceleration of the station. Grade, cross slope and vertical curvature
/// change the demand and the load. Works on any spacing, so that the line search and the driver share it.
/// </summary>
public static class LimitProfile
{
    private const float G = DriverCapability.Gravity;

    /// <summary>Geometry of a closed line, station by station; <c>Step</c> is the distance to the next station.</summary>
    public readonly ref struct Course(ReadOnlySpan<float> curvature, ReadOnlySpan<float> step, ReadOnlySpan<float> grade, ReadOnlySpan<float> bank, ReadOnlySpan<float> vertical)
    {
        public readonly ReadOnlySpan<float> Curvature = curvature, Step = step, Grade = grade, Bank = bank, Vertical = vertical;
    }

    public static float[] Compute(LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> scale = default, ReadOnlySpan<float> brake = default, ReadOnlySpan<float> boost = default, float grip = 1f)
    {
        float[] speed = new float[path.Count];
        Fill(speed, path, envelope, use, scale, brake, boost, grip);
        return speed;
    }

    /// <summary>As <see cref="Compute"/> into a caller-owned array. <paramref name="scale"/> multiplies the cornering speed of each station <paramref name="brake"/> its share of the braking limit (empty: one), and <paramref name="boost"/> adds to its drive, in m/s² (<see cref="HybridPlan"/>); under a reduced grip the sum of the throttle and the boost stays under <c>grip</c> times the drive limit.
    /// <paramref name="grip"/> is the share of the grip of the road the driver reads the profile at (one: the envelope as measured): the load of every station is multiplied by it, and the throttle cannot ask more than <c>grip</c> times the drive limit.</summary>
    public static void Fill(Span<float> speed, LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> scale = default, ReadOnlySpan<float> brake = default, ReadOnlySpan<float> boost = default, float grip = 1f)
    {
        Span<float> step = stackalloc float[1] { path.StepMeters };
        Course course = new(path.Curvature, step, path.Grade, path.Bank, path.VerticalCurvature);
        for (int i = 0; i < speed.Length; i++)
            speed[i] = CornerSpeed(in course, i, envelope, use.Lateral, grip) * (scale.IsEmpty ? 1f : scale[i]);
        Propagate(speed, in course, envelope, use, brake, boost, grip);
    }

    /// <summary>Share of the load of a dip that turns into grip: the tyres give less per newton, and the suspension takes its time. A crest takes all of its own.</summary>
    private const float DipShare = .5f;

    /// <summary>Grip over the one of a flat road, from the vertical curvature.</summary>
    private static float Load(in Course course, int i, float speed) => Load(in course, i, speed, 1f);

    private static float Load(in Course course, int i, float speed, float grip)
    {
        float extra = speed * speed * course.Vertical[i] / G;
        return Math.Clamp(1f + (extra > 0f ? DipShare * extra : extra), .4f, 1.4f) * grip;
    }

    /// <summary>Lateral acceleration the tyres have to give at a station (absolute value).</summary>
    public static float LateralDemand(float curvature, float bank, float speed) => MathF.Abs(speed * speed * curvature - G * bank);

    /// <summary>Fastest steady speed at a station: the tyres hold the turn while the car keeps its speed.</summary>
    public static float CornerSpeed(in Course course, int i, LimitEnvelope envelope, float use, float grip = 1f)
    {
        float k = course.Curvature[i], bank = course.Bank[i], hold = G * course.Grade[i];
        bool Holds(in Course c, float v)
        {
            float load = Load(in c, i, v, grip);
            return LateralDemand(k, bank, v) <= use * load * envelope.LateralLimit(v, hold / load);
        }
        float high = envelope.MaxSpeedMps, low = 4f;
        if (MathF.Abs(k) < 1e-4f || Holds(in course, high)) return high;
        for (int n = 0; n < 12; n++)
        {
            float mid = .5f * (low + high);
            if (Holds(in course, mid)) low = mid; else high = mid;
        }
        return low;
    }

    /// <summary>Braking backwards then drive forwards over the closed course, until the speeds stop moving.</summary>
    public static void Propagate(Span<float> speed, in Course course, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> brake = default, ReadOnlySpan<float> boost = default, float grip = 1f)
    {
        float full = grip < 1f ? DriveCeiling(envelope) : 0f;
        int count = speed.Length, slowest = 0;
        for (int i = 1; i < count; i++) if (speed[i] < speed[slowest]) slowest = i;
        // From the slowest corner one turn is enough: nothing before it can lower its speed.
        for (int n = count; n > 0; n--)
        {
            int next = (slowest + n) % count, i = (slowest + n - 1) % count;
            if (speed[i] <= speed[next]) continue;
            float a = Longitudinal(in course, next, speed[next], envelope, brake.IsEmpty ? use : use with { Brake = MathF.Min(1f, use.Brake * brake[next]), Trail = MathF.Min(1f, use.Trail * brake[next]) }, braking: true, grip, full);
            speed[i] = MathF.Min(speed[i], MathF.Sqrt(MathF.Max(1f, speed[next] * speed[next] - 2f * Step(in course, i) * a)));
        }
        for (int n = 0; n < count; n++)
        {
            int i = (slowest + n) % count, next = (slowest + n + 1) % count;
            if (speed[next] <= speed[i]) continue;
            float extra = boost.IsEmpty ? 0f : boost[i];
            float a = Longitudinal(in course, i, speed[i], envelope, use, braking: false, grip, full, extra) + (grip < 1f ? 0f : extra);
            speed[next] = MathF.Min(speed[next], MathF.Sqrt(MathF.Max(1f, speed[i] * speed[i] + 2f * Step(in course, i) * a)));
        }
    }

    private static float Step(in Course course, int i) => course.Step.Length == 1 ? course.Step[0] : course.Step[i];

    /// <summary>Acceleration of the car along the line, in m/s², at the end of the envelope asked for.</summary>
    private static float Longitudinal(in Course course, int i, float speed, LimitEnvelope envelope, LimitUse use, bool braking, float grip, float ceiling, float boost = 0f)
    {
        float flat = Load(in course, i, speed), load = grip < 1f ? Load(in course, i, speed, grip) : flat;
        float lateral = LateralDemand(course.Curvature[i], course.Bank[i], speed) / (use.Lateral * load);
        envelope.LongitudinalRange(speed, lateral, out float brake, out float drive);
        float share = braking ? float.Lerp(use.Brake, use.Trail, Math.Clamp(lateral / envelope.LateralLimit(speed, 0f), 0f, 1f)) : 0f;
        float a = braking ? MathF.Min(brake * share * load, 0f) : MathF.Max(grip < 1f ? MathF.Min(drive * use.Drive * MathF.Min(flat, 1f) + boost, grip * ceiling) : drive * use.Drive * MathF.Min(load, 1f), 0f);
        return a - G * course.Grade[i];
    }

    /// <summary>Largest drive limit of the envelope over its speeds, in m/s²: what the tyres could give to the throttle at the best of the engine.</summary>
    private static float DriveCeiling(LimitEnvelope envelope)
    {
        float best = 0f;
        foreach (float drive in envelope.Data.DriveMps2) best = MathF.Max(best, drive);
        return best;
    }

    /// <summary>Time around the closed course, in seconds.</summary>
    public static float LapSeconds(ReadOnlySpan<float> speed, float step)
    {
        double t = 0;
        for (int i = 0; i < speed.Length; i++) t += 2f * step / (speed[i] + speed[i + 1 == speed.Length ? 0 : i + 1]);
        return (float)t;
    }
}
