namespace RacingGame.AI.Limit;

/// <summary>
/// Speed profiles of one line over one envelope, shared by every driver of the course: one for each grip of <see cref="GripRows"/> and each share of the braking
/// of <see cref="BrakeRows"/> (what is left of it when the brakes fade). Built once, read-only afterwards, so that no driver recomputes a profile.
/// </summary>
public sealed class LimitCourse
{
    /// <summary>Shares of the grip the profiles are computed for, the envelope as measured first.</summary>
    public static readonly float[] GripRows = [1f, .9f, .8f, .7f, .6f, .45f, .3f];
    /// <summary>Shares of the planned braking the profiles are computed for.</summary>
    public static readonly float[] BrakeRows = [1f, .85f, .7f, .55f, .4f];

    private readonly float[][] _speeds;
    private readonly float[] _lapSeconds;
    private readonly float[] _boost;

    /// <param name="allGrips">False: only the first grip row is computed (the line search drives one candidate per course and reads nothing else).</param>
    /// <param name="boost">Acceleration the motor of a hybrid car adds at each station, in m/s² (<see cref="HybridPlan"/>); empty: none.</param>
    public LimitCourse(LimitPath path, LimitEnvelope envelope, LimitUse use, ReadOnlySpan<float> speedScale, ReadOnlySpan<float> brakeScale, bool allGrips = true, ReadOnlySpan<float> boost = default)
    {
        Path = path;
        Envelope = envelope;
        Use = use;
        _boost = boost.IsEmpty ? new float[path.Count] : boost.ToArray();
        int grips = allGrips ? GripRows.Length : 1;
        _speeds = new float[grips * BrakeRows.Length][];
        _lapSeconds = new float[grips];
        for (int g = 0; g < grips; g++)
        {
            for (int b = 0; b < BrakeRows.Length; b++)
            {
                LimitUse row = b == 0 ? use : use with { Brake = use.Brake * BrakeRows[b], Trail = use.Trail * BrakeRows[b] };
                _speeds[g * BrakeRows.Length + b] = LimitProfile.Compute(path, envelope, row, speedScale, brakeScale, _boost, GripRows[g]);
            }
            _lapSeconds[g] = LimitProfile.LapSeconds(_speeds[g * BrakeRows.Length], path.StepMeters);
        }
    }

    /// <summary>Course with given profiles, laid out grip row by grip row, braking rows within: for the tests of the reading.</summary>
    internal LimitCourse(LimitPath path, LimitEnvelope envelope, LimitUse use, float[][] speeds)
    {
        (Path, Envelope, Use, _speeds, _boost) = (path, envelope, use, speeds, new float[path.Count]);
        _lapSeconds = new float[speeds.Length / BrakeRows.Length];
        for (int g = 0; g < _lapSeconds.Length; g++) _lapSeconds[g] = LimitProfile.LapSeconds(speeds[g * BrakeRows.Length], path.StepMeters);
    }

    public LimitPath Path { get; }
    public LimitEnvelope Envelope { get; }
    public LimitUse Use { get; }
    /// <summary>Acceleration the motor of a hybrid car adds at each station, in m/s² (zeros without one).</summary>
    public ReadOnlySpan<float> Boost => _boost;
    /// <summary>Grip rows computed: all of <see cref="GripRows"/> or the first one.</summary>
    public int GripCount => _lapSeconds.Length;

    /// <summary>Profile of a grip row and a braking row, station by station, in m/s.</summary>
    public ReadOnlySpan<float> Speeds(int gripRow, int brakeRow) => _speeds[gripRow * BrakeRows.Length + brakeRow];

    /// <summary>Speed at a position along the line, in stations (fractions read linearly, the line being closed), for a grip and a share of the braking:
    /// linear between the two grip rows around <paramref name="grip"/>, then between the two braking rows around <paramref name="brakes"/>. Below the last row,
    /// the speed of the last one times <c>√(g / g_last)</c>. At one or more, only the first row is read.</summary>
    public float ReadSpeed(float position, float grip, float brakes)
    {
        int count = _lapSeconds.Length;
        if (grip >= 1f || count == 1) return AtGrip(0, position, brakes);
        int row = 0;
        while (row < GripRows.Length - 1 && grip < GripRows[row + 1]) row++;
        if (grip < GripRows[^1]) return AtGrip(GripRows.Length - 1, position, brakes) * MathF.Sqrt(MathF.Max(grip, 0f) / GripRows[^1]);
        float t = (GripRows[row] - grip) / (GripRows[row] - GripRows[row + 1]);
        return float.Lerp(AtGrip(row, position, brakes), AtGrip(row + 1, position, brakes), t);
    }

    /// <summary>Time of a lap at a grip row, with the braking as planned, in seconds.</summary>
    public float LapSeconds(int gripRow) => _lapSeconds[gripRow];

    /// <summary>Share of the grip that costs a lap time <paramref name="gap"/> (a fraction of the lap) over the one of the full grip: see <see cref="LimitLevel.ShareForGap"/>.</summary>
    public float ShareForGap(float gap) => LimitLevel.ShareForGap(GripRows.AsSpan(0, _lapSeconds.Length), _lapSeconds, gap);

    /// <summary>Share of the grip that costs a lap time <paramref name="gap"/> over the one of the full grip, in real laps: see <see cref="LimitLevel.ShareForRealGap"/>.</summary>
    public float ShareForRealGap(float gap, float referenceSeconds) => LimitLevel.ShareForRealGap(GripRows.AsSpan(0, _lapSeconds.Length), _lapSeconds, referenceSeconds, gap);

    private float AtGrip(int gripRow, float position, float brakes)
    {
        int row = 0;
        while (row < BrakeRows.Length - 2 && brakes < BrakeRows[row + 1]) row++;
        int at = gripRow * BrakeRows.Length;
        float mix = (BrakeRows[row] - brakes) / (BrakeRows[row] - BrakeRows[row + 1]);
        return float.Lerp(Read(_speeds[at + row], position), Read(_speeds[at + row + 1], position), mix);
    }

    private static float Read(float[] values, float position)
    {
        int i = (int)MathF.Floor(position), count = values.Length;
        float t = position - i;
        while (i < 0) i += count;
        while (i >= count) i -= count;
        return float.Lerp(values[i], values[i + 1 == count ? 0 : i + 1], t);
    }
}
