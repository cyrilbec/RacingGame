using System.Numerics;

namespace RacingGame.AI.Limit;

/// <summary>
/// A closed line resampled evenly along its own length, with the heading and the curvature a driver at the limit needs without steps: a uniform cubic
/// B-spline (continuous curvature) fitted by least squares to the 5 m points of a <see cref="RacingLine"/>, one control point every two nodes.
/// A piecewise reading of the nodes has centimetre ripples that a car on the edge of its grip cannot follow.
/// </summary>
public sealed class LimitPath
{
    /// <summary>Nominal distance between stations, in metres.</summary>
    public const float NominalStepMeters = 2f;
    private const int Fine = 8;

    public DrivableCorridor Corridor { get; }
    public int Count { get; }
    /// <summary>Distance between stations along the line, in metres.</summary>
    public float StepMeters { get; }
    public float LengthMeters { get; }
    public Vector2[] Points { get; }
    /// <summary>Unit tangent at each station.</summary>
    public Vector2[] Tangents { get; }
    /// <summary>Signed curvature (1/m, positive to the left).</summary>
    public float[] Curvature { get; }
    /// <summary>Sine of the grade (positive uphill), sine of the cross slope (positive when it helps a left turn) and vertical curvature (positive in a dip).</summary>
    public float[] Grade { get; }
    public float[] Bank { get; }
    public float[] VerticalCurvature { get; }
    /// <summary>Corridor node, as a fraction, at each station.</summary>
    public float[] NodeAt { get; }
    /// <summary>Offset from the road axis at each corridor node, in metres, positive to the right.</summary>
    public float[] NodeOffsets { get; }

    public LimitPath(RacingLine line) : this(line.Corridor, Fit(line)) { }

    /// <param name="control">Control points of the periodic B-spline; their number divides the corridor node range evenly.</param>
    internal LimitPath(DrivableCorridor corridor, Vector2[] control)
    {
        if (!corridor.IsLoop) throw new ArgumentException("The limit path needs a closed course.", nameof(corridor));
        Corridor = corridor;
        int m = control.Length, dense = corridor.Count * Fine;
        float scale = m / (float)corridor.Count;
        Vector2[] point = new Vector2[dense + 1];
        float[] length = new float[dense + 1];
        for (int i = 0; i <= dense; i++)
        {
            Evaluate(control, i / (float)Fine * scale, out point[i], out _, out _);
            if (i > 0) length[i] = length[i - 1] + Vector2.Distance(point[i], point[i - 1]);
        }
        LengthMeters = length[dense];
        Count = Math.Max(16, (int)MathF.Round(LengthMeters / NominalStepMeters));
        StepMeters = LengthMeters / Count;
        Points = new Vector2[Count];
        Tangents = new Vector2[Count];
        Curvature = new float[Count];
        Grade = new float[Count];
        Bank = new float[Count];
        VerticalCurvature = new float[Count];
        NodeAt = new float[Count];
        int k = 0;
        for (int i = 0; i < Count; i++)
        {
            float s = i * StepMeters;
            while (k < dense - 1 && length[k + 1] < s) k++;
            float node = (k + Math.Clamp((s - length[k]) / MathF.Max(length[k + 1] - length[k], 1e-6f), 0f, 1f)) / Fine;
            Evaluate(control, node * scale, out Points[i], out Vector2 first, out Vector2 second);
            float speed = MathF.Max(first.Length(), 1e-6f);
            Tangents[i] = first / speed;
            Curvature[i] = (first.X * second.Y - first.Y * second.X) / (speed * speed * speed);
            NodeAt[i] = node;
            int n = (int)node;
            float t = node - n;
            Grade[i] = float.Lerp(corridor.Grade(n), corridor.Grade(n + 1), t);
            Bank[i] = float.Lerp(corridor.Bank(n), corridor.Bank(n + 1), t);
            VerticalCurvature[i] = float.Lerp(corridor.VerticalCurvature(n), corridor.VerticalCurvature(n + 1), t);
        }
        NodeOffsets = new float[corridor.Count];
        for (int i = 0; i < corridor.Count; i++) NodeOffsets[i] = OffsetAt(corridor, control, scale, i);
    }

    /// <summary>Offset of the spline at a corridor node: the curve point nearest to the node's cross section (one Newton step on the parameter is enough at 5 m).</summary>
    internal static float OffsetAt(DrivableCorridor corridor, Vector2[] control, float scale, int node)
    {
        Vector2 centre = corridor.Centre(node), normal = corridor.Right(node), along = new(-normal.Y, normal.X);
        float u = node * scale;
        Evaluate(control, u, out Vector2 p, out Vector2 d, out _);
        for (int i = 0; i < 2; i++)
        {
            float slope = Vector2.Dot(d, along);
            if (MathF.Abs(slope) < 1e-3f) break;
            u -= Math.Clamp(Vector2.Dot(p - centre, along) / slope, -.5f, .5f);
            Evaluate(control, u, out p, out d, out _);
        }
        return Vector2.Dot(p - centre, normal);
    }


    /// <summary>Position and derivatives of the periodic uniform cubic B-spline at parameter <paramref name="u"/> (one unit per control point).</summary>
    internal static void Evaluate(Vector2[] control, float u, out Vector2 point, out Vector2 first, out Vector2 second)
    {
        int m = control.Length, k = (int)MathF.Floor(u);
        float t = u - k, r = 1f - t;
        Vector2 a = control[Wrap(k - 1, m)], b = control[Wrap(k, m)], c = control[Wrap(k + 1, m)], d = control[Wrap(k + 2, m)];
        point = (r * r * r * a + (3 * t * t * t - 6 * t * t + 4) * b + (-3 * t * t * t + 3 * t * t + 3 * t + 1) * c + t * t * t * d) / 6f;
        first = (-r * r * a + (3 * t * t - 4 * t) * b + (-3 * t * t + 2 * t + 1) * c + t * t * d) / 2f;
        second = r * a + (3 * t - 2) * b + (1 - 3 * t) * c + t * d;
    }

    private static int Wrap(int i, int count) => ((i % count) + count) % count;

    /// <summary>Control points whose curve passes closest to the nodes of the line (least squares, conjugate gradient, fixed number of iterations).</summary>
    internal static Vector2[] Fit(RacingLine line)
    {
        DrivableCorridor corridor = line.Corridor;
        if (!corridor.IsLoop) throw new ArgumentException("The limit path needs a closed course.", nameof(line));
        int n = corridor.Count, m = n / 2;
        float scale = m / (float)n;
        int[] cell = new int[n];
        float[] weight = new float[4 * n];
        for (int i = 0; i < n; i++)
        {
            float u = i * scale;
            int k = (int)u;
            float t = u - k, r = 1f - t;
            cell[i] = k;
            weight[4 * i] = r * r * r / 6f;
            weight[4 * i + 1] = (3 * t * t * t - 6 * t * t + 4) / 6f;
            weight[4 * i + 2] = (-3 * t * t * t + 3 * t * t + 3 * t + 1) / 6f;
            weight[4 * i + 3] = t * t * t / 6f;
        }
        // Offsets around a local origin keep single precision well away from the size of a circuit.
        Vector2 origin = line.Points[0];
        Vector2[] x = new Vector2[m], residual = new Vector2[m], direction = new Vector2[m], product = new Vector2[m], sampled = new Vector2[n];
        for (int j = 0; j < m; j++) x[j] = line.Points[Math.Min(n - 1, (int)MathF.Round(j / scale))] - origin;

        void Sample(Vector2[] c)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 sum = default;
                for (int q = 0; q < 4; q++) sum += weight[4 * i + q] * c[Wrap(cell[i] - 1 + q, m)];
                sampled[i] = sum;
            }
        }
        void Gather(Vector2[] result)
        {
            Array.Clear(result);
            for (int i = 0; i < n; i++)
                for (int q = 0; q < 4; q++) result[Wrap(cell[i] - 1 + q, m)] += weight[4 * i + q] * sampled[i];
        }

        Sample(x);
        for (int i = 0; i < n; i++) sampled[i] = line.Points[i] - origin - sampled[i];
        Gather(residual);
        Array.Copy(residual, direction, m);
        double energy = residual.Sum(v => (double)v.LengthSquared());
        for (int iteration = 0; iteration < 60 && energy > 1e-10; iteration++)
        {
            Sample(direction);
            double curvature = sampled.Sum(v => (double)v.LengthSquared());
            if (curvature < 1e-20) break;
            float alpha = (float)(energy / curvature);
            for (int j = 0; j < m; j++) x[j] += alpha * direction[j];
            Gather(product);
            for (int j = 0; j < m; j++) residual[j] -= alpha * product[j];
            double next = residual.Sum(v => (double)v.LengthSquared());
            float beta = (float)(next / energy);
            for (int j = 0; j < m; j++) direction[j] = residual[j] + beta * direction[j];
            energy = next;
        }
        for (int j = 0; j < m; j++) x[j] += origin;
        return x;
    }
}
