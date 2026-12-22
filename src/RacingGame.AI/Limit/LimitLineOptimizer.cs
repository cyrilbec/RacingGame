using System.Numerics;

namespace RacingGame.AI.Limit;

/// <summary>How <see cref="LimitLineOptimizer"/> searches.</summary>
public sealed record LimitLineOptions
{
    /// <summary>Distance kept from the corridor limits, in metres (negative: the line may pass them).</summary>
    public float InsetMeters { get; init; } = .2f;
    public LimitUse Use { get; init; } = LimitUse.Full;
    /// <summary>Sweeps over the line at each width and step of the moves.</summary>
    public int Sweeps { get; init; } = 3;
    /// <summary>Cost of the yaw acceleration the line asks for, in seconds per metre and (rad/s²)²: it keeps the line smooth where that costs almost nothing.</summary>
    public float YawAccelerationCost { get; init; } = 2e-6f;
}

/// <summary>
/// Looks for the line that minimises the lap time of the <see cref="LimitProfile"/> inside a corridor. The line is a periodic cubic B-spline (one control
/// point every two nodes): every candidate has a continuous curvature. The search moves smooth bumps of the control points sideways, wide ones first,
/// and keeps a move when the lap gets shorter. Deterministic: fixed order, no random number, no clock.
/// </summary>
public sealed class LimitLineOptimizer
{
    private const int PerNode = 2;
    private readonly DrivableCorridor _corridor;
    private readonly LimitEnvelope _envelope;
    private readonly LimitLineOptions _options;
    private readonly int _controls, _samples;
    private readonly float _scale;
    private readonly Vector2[] _base, _normal, _control, _point;
    private readonly float[] _offset, _curvature, _step, _grade, _bank, _vertical, _corner, _speed, _excess;

    private LimitLineOptimizer(DrivableCorridor corridor, LimitEnvelope envelope, LimitLineOptions options, Vector2[] start)
    {
        (_corridor, _envelope, _options) = (corridor, envelope, options);
        _controls = start.Length;
        _scale = _controls / (float)corridor.Count;
        _samples = corridor.Count * PerNode;
        _base = start;
        _normal = new Vector2[_controls];
        for (int j = 0; j < _controls; j++)
        {
            float node = j / _scale;
            int n = (int)node;
            _normal[j] = Vector2.Normalize(Vector2.Lerp(corridor.Right(n), corridor.Right(n + 1), node - n));
        }
        _control = (Vector2[])start.Clone();
        _offset = new float[_controls];
        _point = new Vector2[_samples];
        (_curvature, _step, _grade, _bank, _vertical, _corner, _speed) = (new float[_samples], new float[_samples], new float[_samples], new float[_samples], new float[_samples], new float[_samples], new float[_samples]);
        _excess = new float[corridor.Count];
        for (int i = 0; i < _samples; i++)
        {
            int n = i / PerNode;
            float t = (i % PerNode) / (float)PerNode;
            _grade[i] = float.Lerp(corridor.Grade(n), corridor.Grade(n + 1), t);
            _bank[i] = float.Lerp(corridor.Bank(n), corridor.Bank(n + 1), t);
            _vertical[i] = float.Lerp(corridor.VerticalCurvature(n), corridor.VerticalCurvature(n + 1), t);
        }
        Refresh(0, _samples);
    }

    /// <summary>Line of least lap time from <paramref name="start"/> (its corridor bounds the search), and that time.</summary>
    public static (RacingLine Line, float Seconds) Optimize(RacingLine start, LimitEnvelope envelope, LimitLineOptions? options = null)
    {
        LimitLineOptimizer search = new(start.Corridor, envelope, options ?? new LimitLineOptions(), LimitPath.Fit(start));
        float seconds = search.Run();
        float[] offsets = new float[start.Corridor.Count];
        for (int i = 0; i < offsets.Length; i++) offsets[i] = LimitPath.OffsetAt(start.Corridor, search._control, search._scale, i);
        return (new RacingLine(start.Corridor, offsets), seconds);
    }

    private float Run()
    {
        float best = Cost();
        foreach (int width in new[] { 16, 8, 4, 2, 1 })
            foreach (float step in new[] { 1f, .4f, .15f, .06f })
                for (int sweep = 0; sweep < _options.Sweeps; sweep++)
                {
                    bool moved = false;
                    for (int j = 0; j < _controls; j += Math.Max(1, width / 2))
                        for (int sign = -1; sign <= 1; sign += 2)
                        {
                            bool gained = false;
                            while (true)
                            {
                                Move(j, width, sign * step);
                                float cost = Cost();
                                if (cost < best - 1e-5f) { best = cost; gained = moved = true; continue; }
                                Move(j, width, -sign * step);
                                break;
                            }
                            if (gained) break;
                        }
                    if (!moved) break;
                }
        // Rebuild from the offsets: the moves back and forth leave rounding behind.
        for (int j = 0; j < _controls; j++) _control[j] = _base[j] + _offset[j] * _normal[j];
        Refresh(0, _samples);
        Cost();
        return Lap();
    }

    private void Move(int centre, int width, float amount)
    {
        for (int d = -width + 1; d < width; d++)
        {
            int j = Wrap(centre + d, _controls);
            _offset[j] += amount * .5f * (1f + MathF.Cos(MathF.PI * d / width));
            _control[j] = _base[j] + _offset[j] * _normal[j];
        }
        int from = (int)MathF.Floor((centre - width - 2) / _scale) * PerNode - 1, to = (int)MathF.Ceiling((centre + width + 2) / _scale) * PerNode + 1;
        Refresh(from, Math.Min(to - from, _samples));
    }

    /// <summary>Geometry, corner speeds and limit excess of a window of samples.</summary>
    private void Refresh(int from, int count)
    {
        for (int n = 0; n < count; n++)
        {
            int i = Wrap(from + n, _samples);
            LimitPath.Evaluate(_control, i / (float)PerNode * _scale, out _point[i], out Vector2 first, out Vector2 second);
            float speed = MathF.Max(first.Length(), 1e-6f);
            _curvature[i] = (first.X * second.Y - first.Y * second.X) / (speed * speed * speed);
            _step[i] = speed * _scale / PerNode;
            if (i % PerNode != 0) continue;
            int node = i / PerNode;
            float offset = Vector2.Dot(_point[i] - _corridor.Centre(node), _corridor.Right(node));
            float low = _corridor.LowerOffset(node) + _options.InsetMeters, high = _corridor.UpperOffset(node) - _options.InsetMeters;
            if (low > high) low = high = .5f * (low + high);
            _excess[node] = MathF.Max(0f, MathF.Max(low - offset, offset - high));
        }
        LimitProfile.Course course = new(_curvature, _step, _grade, _bank, _vertical);
        for (int n = 0; n < count; n++)
        {
            int i = Wrap(from + n, _samples);
            _corner[i] = LimitProfile.CornerSpeed(in course, i, _envelope, _options.Use.Lateral);
        }
    }

    private float Lap()
    {
        double t = 0;
        for (int i = 0; i < _samples; i++) t += 2f * _step[i] / (_speed[i] + _speed[i + 1 == _samples ? 0 : i + 1]);
        return (float)t;
    }

    private float Cost()
    {
        Array.Copy(_corner, _speed, _samples);
        LimitProfile.Propagate(_speed, new LimitProfile.Course(_curvature, _step, _grade, _bank, _vertical), _envelope, _options.Use);
        double cost = 0;
        for (int i = 0; i < _samples; i++)
        {
            int next = i + 1 == _samples ? 0 : i + 1;
            float v = _speed[i], yaw = v * v * (_curvature[next] - _curvature[i]) / _step[i];
            cost += 2f * _step[i] / (v + _speed[next]) + _options.YawAccelerationCost * yaw * yaw * _step[i];
        }
        for (int n = 0; n < _excess.Length; n++) cost += .5f * _excess[n] + 20f * _excess[n] * _excess[n];
        return (float)cost;
    }

    private static int Wrap(int i, int count) => ((i % count) + count) % count;
}
