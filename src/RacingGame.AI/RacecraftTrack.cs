namespace RacingGame.AI;

/// <summary>What <see cref="RacecraftPlanner"/> knows of a line: speeds, braking points, sense and exit of the corners. Immutable: every car on the same line shares it,
/// whatever its level (the planner scales the speeds with the one its driver reports).</summary>
public sealed class RacecraftTrack
{
    /// <summary>Curvature under which the line counts as straight, in 1/m.</summary>
    public const float StraightCurvature = 1f / 400f;
    private const float BrakingMps2 = 3f, MinDropMps = 2f;
    private const int MaxExitNodes = 60;

    private readonly DrivableCorridor _corridor;
    private readonly float[] _speed, _curvature, _brake, _straight, _exit, _apex;
    private readonly int[] _onset;
    private readonly sbyte[] _turn;
    private readonly bool[] _corner;

    /// <param name="lineSpeeds">Speed of the line at every node of its corridor, in m/s.</param>
    public RacecraftTrack(RacingLine line, IReadOnlyList<float> lineSpeeds)
    {
        _corridor = line.Corridor;
        int count = _corridor.Count;
        if (lineSpeeds.Count != count) throw new ArgumentException("The race driver needs one speed per corridor node.", nameof(lineSpeeds));
        _speed = [.. lineSpeeds];
        _curvature = [.. line.Curvature];
        _brake = new float[count];
        _straight = new float[count];
        _exit = new float[count];
        _apex = new float[count];
        Array.Fill(_apex, float.PositiveInfinity);
        _onset = new int[count];
        _turn = new sbyte[count];
        _corner = new bool[count];
        Array.Fill(_brake, float.PositiveInfinity);
        Array.Fill(_exit, float.PositiveInfinity);
        Array.Fill(_onset, -1);
        FillBends();
        FillBraking();
    }

    public float SpacingMeters => _corridor.SpacingMeters;

    /// <summary>Node of a fractional position, wrapped on a loop and clamped on an open course.</summary>
    public int Node(float fractionalNode) => _corridor.Index((int)MathF.Floor(fractionalNode));

    /// <summary>Fractional position after a distance in metres, kept in the range of the nodes.</summary>
    public float Move(float fractionalNode, float meters)
    {
        float s = fractionalNode + meters / _corridor.SpacingMeters;
        if (!_corridor.IsLoop) return Math.Clamp(s, 0f, _corridor.Count - 1);
        s %= _corridor.Count;
        if (s < 0f) s += _corridor.Count;
        return s < _corridor.Count ? s : 0f;
    }

    public float Speed(int node) => _speed[_corridor.Index(node)];
    /// <summary>Signed curvature of the line, positive to the left.</summary>
    public float Curvature(int node) => _curvature[_corridor.Index(node)];
    /// <summary>Distance to the next braking point; zero while braking, +∞ without one.</summary>
    public float BrakeMeters(float s) => Rest(_brake, s);
    /// <summary>Distance to the next bend; zero inside it, +∞ without one.</summary>
    public float StraightMeters(float s) => Rest(_straight, s);
    /// <summary>Distance to the exit of the next corner the line brakes for; +∞ without one.</summary>
    public float ExitMeters(float s) => Rest(_exit, s);
    /// <summary>Distance to the end of the braking of the next corner, where the line takes its apex; +∞ without one.</summary>
    public float ApexMeters(float s) => Rest(_apex, s);
    /// <summary>Node of the next braking point, which names the straight before it; -1 without one.</summary>
    public int Onset(float s) => _onset[Node(s)];
    /// <summary>Sense of the next corner: one to the left, minus one to the right, zero without one.</summary>
    public int Turn(float s) => _turn[Node(s)];
    /// <summary>Between a braking point and the exit of its corner. A bend taken flat out is not a corner.</summary>
    public bool InCorner(float s) => _corner[Node(s)];

    private float Rest(float[] table, float s)
    {
        float fraction = s - MathF.Floor(s);
        return MathF.Max(0f, table[Node(s)] - fraction * _corridor.SpacingMeters);
    }

    private void FillBends()
    {
        int count = _corridor.Count;
        float distance = float.PositiveInfinity;
        sbyte turn = 0;
        // The second pass carries the first bend of a loop back over the closing node.
        for (int n = (_corridor.IsLoop ? 2 * count : count) - 1; n >= 0; n--)
        {
            int i = n % count;
            distance += _corridor.SpacingMeters;
            if (MathF.Abs(_curvature[i]) > StraightCurvature) (distance, turn) = (0f, (sbyte)MathF.Sign(_curvature[i]));
            (_straight[i], _turn[i]) = (distance, turn);
        }
    }

    private void FillBraking()
    {
        int count = _corridor.Count, start = 0;
        bool loop = _corridor.IsLoop;
        // The fastest node of a loop is never inside a braking zone.
        if (loop)
            for (int i = 1; i < count; i++)
                if (_speed[i] > _speed[start]) start = i;
        int last = loop ? start + count : count - 1;
        List<(int Begin, int End)> zones = [];
        for (int n = start; n < last; n++)
        {
            float v = Speed(n), next = Speed(n + 1);
            if (v * v - next * next <= 2f * BrakingMps2 * _corridor.SpacingMeters) continue;
            int end = n + 1;
            while (end < last && Speed(end + 1) < Speed(end) - .01f) end++;
            if (v - Speed(end) >= MinDropMps) zones.Add((n, end));
            n = end - 1;
        }
        for (int z = 0; z < zones.Count; z++)
        {
            (int begin, int end) = zones[z];
            float sharpest = 0f;
            for (int n = begin; n <= end + 4; n++)
                if (MathF.Abs(Curvature(n)) > MathF.Abs(sharpest)) sharpest = Curvature(n);
            int exit = end;
            while (exit < end + MaxExitNodes && (loop || exit < count - 1) && MathF.Abs(Curvature(exit)) > StraightCurvature) exit++;
            for (int n = begin; n <= exit; n++) _corner[_corridor.Index(n)] = true;
            int from = z > 0 ? zones[z - 1].End + 1 : loop ? zones[^1].End + 1 - count : 0;
            for (int n = from; n <= end; n++)
            {
                int i = _corridor.Index(n);
                _brake[i] = Math.Max(0, begin - n) * _corridor.SpacingMeters;
                _exit[i] = (exit - n) * _corridor.SpacingMeters;
                _apex[i] = (end - n) * _corridor.SpacingMeters;
                _onset[i] = _corridor.Index(begin);
                _turn[i] = (sbyte)MathF.Sign(sharpest);
            }
        }
    }
}
