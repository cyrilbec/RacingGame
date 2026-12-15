using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Aero;

/// <summary>Interpolation of the aero map and of its yaw polar. The tangents are computed at configuration; sampling allocates nothing.</summary>
internal sealed class AeroMapInterpolator
{
    private AeroMapCell[][] _mapRearTangents = [];
    private float[] _yawRetentionTangents = [], _yawBalanceTangents = [];

    // Interpolation of the aero map: monotone cubic Hermite (Fritsch-Butland tangents), nested rear then front. Exact at the nodes,
    // never outside the interval of the two neighbouring nodes on monotone data, and the slope at a node is the same on both cells.
    private static (int Index, float T) MapInterval(float[] axis, float value)
    {
        int index = Array.BinarySearch(axis, value);
        if (index < 0) index = ~index - 1;
        index = Math.Clamp(index, 0, axis.Length - 2);
        return (index, Math.Clamp((value - axis[index]) / (axis[index + 1] - axis[index]), 0f, 1f));
    }

    public void Build(AeroMapSpec? map)
    {
        if (map is null)
        {
            _mapRearTangents = [];
            _yawRetentionTangents = _yawBalanceTangents = [];
            return;
        }
        float[] rear = map.RearHeightsMeters;
        _mapRearTangents = new AeroMapCell[map.Cells.Length][];
        float[] y = new float[rear.Length], m = new float[rear.Length], dragTan = new float[rear.Length], balanceTan = new float[rear.Length];
        for (int row = 0; row < map.Cells.Length; row++)
        {
            AeroMapCell[] cells = map.Cells[row];
            for (int j = 0; j < rear.Length; j++) y[j] = cells[j].DownforceCoefficient;
            PchipTangents(rear, y, m);
            for (int j = 0; j < rear.Length; j++) y[j] = cells[j].DragCoefficient;
            PchipTangents(rear, y, dragTan);
            for (int j = 0; j < rear.Length; j++) y[j] = cells[j].FrontBalance;
            PchipTangents(rear, y, balanceTan);
            _mapRearTangents[row] = new AeroMapCell[rear.Length];
            for (int j = 0; j < rear.Length; j++) _mapRearTangents[row][j] = new(m[j], dragTan[j], balanceTan[j]);
        }
        AeroMapYawPoint[] polar = map.YawPolar;
        _yawRetentionTangents = new float[polar.Length];
        _yawBalanceTangents = new float[polar.Length];
        if (polar.Length == 0) return;
        float[] angle = new float[polar.Length], values = new float[polar.Length];
        for (int i = 0; i < polar.Length; i++) { angle[i] = polar[i].AngleDeg; values[i] = polar[i].DownforceRetention; }
        PchipTangents(angle, values, _yawRetentionTangents);
        for (int i = 0; i < polar.Length; i++) values[i] = polar[i].FrontBalanceOffset;
        PchipTangents(angle, values, _yawBalanceTangents);
    }

    private static void PchipTangents(float[] x, float[] y, float[] tangents)
    {
        int n = x.Length;
        if (n < 2) { Array.Clear(tangents); return; }
        if (n == 2) { tangents[0] = tangents[1] = (y[1] - y[0]) / (x[1] - x[0]); return; }
        for (int k = 1; k < n - 1; k++)
            tangents[k] = PchipInterior((y[k] - y[k - 1]) / (x[k] - x[k - 1]), (y[k + 1] - y[k]) / (x[k + 1] - x[k]), x[k] - x[k - 1], x[k + 1] - x[k]);
        tangents[0] = PchipEdge((y[1] - y[0]) / (x[1] - x[0]), (y[2] - y[1]) / (x[2] - x[1]), x[1] - x[0], x[2] - x[1]);
        tangents[n - 1] = PchipEdge((y[n - 1] - y[n - 2]) / (x[n - 1] - x[n - 2]), (y[n - 2] - y[n - 3]) / (x[n - 2] - x[n - 3]),
            x[n - 1] - x[n - 2], x[n - 2] - x[n - 3]);
    }

    /// <summary>Weighted harmonic mean of the two secants (zero at an extremum): the cubic stays monotone in both cells.</summary>
    private static float PchipInterior(float secantPrev, float secantNext, float hPrev, float hNext)
    {
        if (secantPrev * secantNext <= 0f) return 0f;
        float w1 = 2f * hNext + hPrev, w2 = hNext + 2f * hPrev;
        return (w1 + w2) / (w1 / secantPrev + w2 / secantNext);
    }

    /// <summary>One-sided three-point slope at the end of an axis, limited so the end cell stays monotone.</summary>
    private static float PchipEdge(float secant0, float secant1, float h0, float h1)
    {
        float m = ((2f * h0 + h1) * secant0 - h0 * secant1) / (h0 + h1);
        if (m * secant0 <= 0f) return 0f;
        if (secant0 * secant1 <= 0f && MathF.Abs(m) > 3f * MathF.Abs(secant0)) return 3f * secant0;
        return m;
    }

    private static float Hermite(float p0, float p1, float m0, float m1, float h, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        float value = (2f * t3 - 3f * t2 + 1f) * p0 + (t3 - 2f * t2 + t) * h * m0 + (3f * t2 - 2f * t3) * p1 + (t3 - t2) * h * m1;
        return Math.Clamp(value, MathF.Min(p0, p1), MathF.Max(p0, p1));
    }

    private static AeroMapCell HermiteCell(in AeroMapCell p0, in AeroMapCell p1, in AeroMapCell m0, in AeroMapCell m1, float h, float t) => new(
        Hermite(p0.DownforceCoefficient, p1.DownforceCoefficient, m0.DownforceCoefficient, m1.DownforceCoefficient, h, t),
        Hermite(p0.DragCoefficient, p1.DragCoefficient, m0.DragCoefficient, m1.DragCoefficient, h, t),
        Hermite(p0.FrontBalance, p1.FrontBalance, m0.FrontBalance, m1.FrontBalance, h, t));

    private static AeroMapCell Slope(in AeroMapCell a, in AeroMapCell b, float h) => new(
        (b.DownforceCoefficient - a.DownforceCoefficient) / h, (b.DragCoefficient - a.DragCoefficient) / h, (b.FrontBalance - a.FrontBalance) / h);

    private static AeroMapCell InteriorCell(in AeroMapCell prev, in AeroMapCell next, float hPrev, float hNext) => new(
        PchipInterior(prev.DownforceCoefficient, next.DownforceCoefficient, hPrev, hNext),
        PchipInterior(prev.DragCoefficient, next.DragCoefficient, hPrev, hNext),
        PchipInterior(prev.FrontBalance, next.FrontBalance, hPrev, hNext));

    private static AeroMapCell EdgeCell(in AeroMapCell s0, in AeroMapCell s1, float h0, float h1) => new(
        PchipEdge(s0.DownforceCoefficient, s1.DownforceCoefficient, h0, h1),
        PchipEdge(s0.DragCoefficient, s1.DragCoefficient, h0, h1),
        PchipEdge(s0.FrontBalance, s1.FrontBalance, h0, h1));

    private AeroMapCell RearAt(AeroMapSpec map, int row, int rearIndex, float rearT)
    {
        float[] rear = map.RearHeightsMeters;
        AeroMapCell[] cells = map.Cells[row], tangents = _mapRearTangents[row];
        return HermiteCell(cells[rearIndex], cells[rearIndex + 1], tangents[rearIndex], tangents[rearIndex + 1],
            rear[rearIndex + 1] - rear[rearIndex], rearT);
    }

    public AeroMapCell Sample(AeroMapSpec map, float frontHeight, float rearHeight)
    {
        float[] axis = map.FrontHeightsMeters;
        var (fi, ft) = MapInterval(axis, frontHeight);
        var (ri, rt) = MapInterval(map.RearHeightsMeters, rearHeight);
        int n = axis.Length;
        float h0 = axis[fi + 1] - axis[fi];
        AeroMapCell c0 = RearAt(map, fi, ri, rt), c1 = RearAt(map, fi + 1, ri, rt);
        AeroMapCell s0 = Slope(c0, c1, h0);
        bool hasPrev = fi > 0, hasNext = fi + 2 < n;
        AeroMapCell cPrev = hasPrev ? RearAt(map, fi - 1, ri, rt) : default, cNext = hasNext ? RearAt(map, fi + 2, ri, rt) : default;
        float hPrev = hasPrev ? axis[fi] - axis[fi - 1] : 0f, hNext = hasNext ? axis[fi + 2] - axis[fi + 1] : 0f;
        AeroMapCell sPrev = hasPrev ? Slope(cPrev, c0, hPrev) : default, sNext = hasNext ? Slope(c1, cNext, hNext) : default;
        AeroMapCell m0 = hasPrev ? InteriorCell(sPrev, s0, hPrev, h0) : hasNext ? EdgeCell(s0, sNext, h0, hNext) : s0;
        AeroMapCell m1 = hasNext ? InteriorCell(s0, sNext, h0, hNext) : hasPrev ? EdgeCell(s0, sPrev, h0, hPrev) : s0;
        return HermiteCell(c0, c1, m0, m1, h0, ft);
    }
    public AeroMapYawPoint Polar(AeroMapYawPoint[] points, float beta)
    {
        if (points.Length == 0) return new(beta, 1f, 0f);
        int index = 1;
        while (index < points.Length - 1 && beta > points[index].AngleDeg) index++;
        AeroMapYawPoint a = points[index - 1], b = points[index];
        float h = b.AngleDeg - a.AngleDeg, t = Math.Clamp((beta - a.AngleDeg) / h, 0f, 1f);
        return new(beta, Hermite(a.DownforceRetention, b.DownforceRetention, _yawRetentionTangents[index - 1], _yawRetentionTangents[index], h, t),
            Hermite(a.FrontBalanceOffset, b.FrontBalanceOffset, _yawBalanceTangents[index - 1], _yawBalanceTangents[index], h, t));
    }}
