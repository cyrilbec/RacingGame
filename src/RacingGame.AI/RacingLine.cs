using System.Numerics;

namespace RacingGame.AI;

/// <summary>
/// A path through a <see cref="DrivableCorridor"/>: one lateral offset per node (positive to the right of the axis),
/// clamped to the corridor limits. The constant-offset line is the starting point; a line optimiser would only need to
/// produce another offset array.
/// </summary>
public sealed class RacingLine
{
    public DrivableCorridor Corridor { get; }
    public IReadOnlyList<float> Offsets { get; }
    public IReadOnlyList<Vector2> Points { get; }
    /// <summary>Signed curvature (1/m, positive to the left) over 10 m chords, so centimetre ripples never read as bends.</summary>
    public IReadOnlyList<float> Curvature { get; }

    public RacingLine(DrivableCorridor corridor, IReadOnlyList<float> offsets)
    {
        if (offsets.Count != corridor.Count)
            throw new ArgumentException("A racing line needs one offset per corridor node.", nameof(offsets));
        Corridor = corridor;
        Vector2[] points = new Vector2[corridor.Count];
        float[] clamped = new float[corridor.Count];
        for (int i = 0; i < points.Length; i++)
        {
            clamped[i] = Math.Clamp(offsets[i], corridor.LowerOffset(i), corridor.UpperOffset(i));
            points[i] = corridor.Point(i, clamped[i]);
        }
        float[] curvature = new float[points.Length];
        for (int i = 0; i < curvature.Length; i++)
            curvature[i] = DrivableCorridor.Curvature(points[corridor.Index(i - 2)], points[i], points[corridor.Index(i + 2)]);
        Offsets = clamped;
        Points = points;
        Curvature = curvature;
    }

    /// <summary>The line at a fixed offset from the axis, held within the corridor where it narrows.</summary>
    public static RacingLine Constant(DrivableCorridor corridor, float offsetMeters) =>
        new(corridor, Enumerable.Repeat(offsetMeters, corridor.Count).ToArray());

    /// <summary>
    /// The line at a fixed offset from the axis, kept <paramref name="marginMeters"/> inside both corridor limits. Where the
    /// corridor is narrower than twice the margin the line runs along its middle. The corridor limits themselves do not
    /// change: the margin is the room a driver leaves for its own tracking error beside a wall or an edge.
    /// </summary>
    public static RacingLine Constant(DrivableCorridor corridor, float offsetMeters, float marginMeters)
    {
        float[] offsets = new float[corridor.Count];
        for (int i = 0; i < offsets.Length; i++)
        {
            float low = corridor.LowerOffset(i) + marginMeters, high = corridor.UpperOffset(i) - marginMeters;
            offsets[i] = low > high ? (low + high) / 2 : Math.Clamp(offsetMeters, low, high);
        }
        return new RacingLine(corridor, offsets);
    }
}
