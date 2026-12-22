namespace RacingGame.AI.Limit;

/// <summary>
/// What a driver keeps from one lap to the next: the share of the planned speed it trusts in each corner. The plan holds for tyres in their window; hot or worn
/// ones hold less, first on the corners that load them most. A corner runs from the start of its braking to the start of the next one. No allocation once built.
/// </summary>
public sealed class CornerConfidence
{
    private const float LeastDropMps = 2f, Lowest = .85f;
    private readonly int[] _corners;
    private readonly float[] _trust;
    private readonly float _loss, _shared, _return;

    /// <param name="loss">Taken off the corner per second of slide.</param>
    /// <param name="shared">Share of that loss taken off every other corner: the same tyres go there.</param>
    /// <param name="returned">Given back per second in a corner without a slide.</param>
    public CornerConfidence(ReadOnlySpan<float> speed, float loss, float shared, float returned)
    {
        (_loss, _shared, _return) = (loss, shared, returned);
        _corners = Split(speed, out int count);
        _trust = new float[count];
        Reset();
    }

    public int Count => _trust.Length;
    public ReadOnlySpan<float> Trust => _trust;

    public void Reset() => Array.Fill(_trust, 1f);

    public int Corner(int station) => _corners[station];

    public float At(int station) => _trust[_corners[station]];

    public void Learn(int station, bool sliding, float dt)
    {
        ref float own = ref _trust[_corners[station]];
        if (!sliding)
        {
            own = MathF.Min(1f, own + _return * dt);
            return;
        }
        float loss = _loss * dt, others = loss * _shared;
        own = MathF.Max(Lowest, own - loss + others);
        for (int i = 0; i < _trust.Length; i++) _trust[i] = MathF.Max(Lowest, _trust[i] - others);
    }

    /// <summary>Corner of each station of a closed speed profile: a new one starts at each top of speed the car then loses at least 2 m/s from.</summary>
    private static int[] Split(ReadOnlySpan<float> speed, out int count)
    {
        int n = speed.Length, start = 0;
        for (int i = 1; i < n; i++) if (speed[i] > speed[start]) start = i;
        int[] corners = new int[n];
        int corner = -1, top = start;
        float low = float.PositiveInfinity;
        bool braking = false;
        for (int k = 1; k <= n; k++)
        {
            int i = (start + k) % n;
            if (braking)
            {
                low = MathF.Min(low, speed[i]);
                if (speed[i] > low + LeastDropMps) (braking, top) = (false, i);
            }
            else if (speed[i] >= speed[top]) top = i;
            else if (speed[i] < speed[top] - LeastDropMps)
            {
                // From the top on, the stations belong to the corner that comes.
                corner++;
                for (int j = top; j != i; j = (j + 1) % n) corners[j] = corner;
                (braking, low) = (true, speed[i]);
            }
            if (i != start) corners[i] = Math.Max(corner, 0);
        }
        count = Math.Max(corner + 1, 1);
        return corners;
    }
}
