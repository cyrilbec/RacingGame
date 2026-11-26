using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// Outlines of a tire for the HUD, drawn from the very shape the 3D tire uses: every point goes through
/// <see cref="TireDeformationVisualizer.Displace"/>, the CPU twin of the vertex shader, so the HUD and the car cannot disagree on
/// radial compression, longitudinal and lateral carcass shift, ground inclination or sidewall bulge. A whole tire deflects by a few
/// millimetres, below one pixel on the HUD, so the shape is magnified by <see cref="Magnification"/> (all channels alike) first.
/// Lengths are metres in the wheel frame: a = axial (+left), f = forward, d = down. Knows nothing about the engine.
/// </summary>
public static class TireHudProfile
{
    /// <summary>Factor applied to every displacement of the shape before drawing. Display only.</summary>
    public const float Magnification = 6f;

    /// <summary>Points of the side outline: one more than the eight tread sectors.</summary>
    public const int SidePointCount = 9;

    /// <summary>Points of the rear section: 2 rim, 2 sidewall, 5 tread.</summary>
    public const int SectionPointCount = 9;

    /// <summary>Half-angle of the side outline around the contact point (rad): the lower arc of the tire, opened at the top.</summary>
    public const float SideHalfAngleRad = 80f * MathF.PI / 180f;

    private const float MaxMagnifiedFractionOfSidewall = .6f;
    private const float MaxMagnifiedInclinationRad = .35f;

    /// <summary>Generic race tire (m), used until the real geometry has been measured on the mesh.</summary>
    public static TireVisualGeometry DefaultGeometry { get; } = new(.35f, .23f, .15f);

    /// <summary>The shape as the HUD draws it: every displacement multiplied by <see cref="Magnification"/>, then bounded.</summary>
    public static TireShapeParameters Magnify(in TireShapeParameters shape, in TireVisualGeometry geometry)
    {
        if (!shape.Enabled) return shape;
        float bound = MaxMagnifiedFractionOfSidewall * (geometry.OuterRadius - geometry.RimRadius);
        return shape with
        {
            Radial = Math.Clamp(shape.Radial * Magnification, 0f, bound),
            Lateral = Math.Clamp(shape.Lateral * Magnification, -bound, bound),
            Longitudinal = Math.Clamp(shape.Longitudinal * Magnification, -bound, bound),
            GroundInclinationRad = Math.Clamp(shape.GroundInclinationRad * Magnification, -MaxMagnifiedInclinationRad, MaxMagnifiedInclinationRad)
        };
    }

    /// <summary>
    /// Side outline (x = f forward, y = d down, metres) of the tread centre line between -80° and +80° around the contact point,
    /// 20° apart. <paramref name="shape"/> is the real shape: it is magnified here.
    /// </summary>
    public static void Side(in TireShapeParameters shape, in TireVisualGeometry geometry, Span<Vector2> points)
    {
        if (points.Length < SidePointCount) throw new ArgumentException("not enough room for the side outline", nameof(points));
        TireShapeParameters drawn = Magnify(shape, geometry);
        float R = geometry.OuterRadius, step = 2f * SideHalfAngleRad / (SidePointCount - 1);
        for (int i = 0; i < SidePointCount; i++)
        {
            float angle = -SideHalfAngleRad + i * step;
            Vector3 moved = TireDeformationVisualizer.Displace(new(0f, R * MathF.Sin(angle), R * MathF.Cos(angle)), drawn, geometry);
            points[i] = new(moved.Y, moved.Z);
        }
    }

    /// <summary>
    /// Rear section at the contact (x = a axial toward the left, y = d down, metres): inner rim edge, sidewall middle, five tread points,
    /// sidewall middle, inner rim edge, from the left side to the right side. <paramref name="shape"/> is the real shape: it is magnified here.
    /// </summary>
    public static void Section(in TireShapeParameters shape, in TireVisualGeometry geometry, Span<Vector2> points)
    {
        if (points.Length < SectionPointCount) throw new ArgumentException("not enough room for the section", nameof(points));
        TireShapeParameters drawn = Magnify(shape, geometry);
        float R = geometry.OuterRadius, Rb = geometry.RimRadius, W = geometry.HalfWidth, middle = .5f * (R + Rb);
        ReadOnlySpan<Vector2> rest =
        [
            new(W, Rb), new(W, middle), new(W, R), new(.5f * W, R), new(0f, R), new(-.5f * W, R), new(-W, R), new(-W, middle), new(-W, Rb)
        ];
        for (int i = 0; i < SectionPointCount; i++)
        {
            Vector3 moved = TireDeformationVisualizer.Displace(new(rest[i].X, 0f, rest[i].Y), drawn, geometry);
            points[i] = new(moved.X, moved.Z);
        }
    }

    /// <summary>
    /// Depth d (m) of the ground plane at axial position <paramref name="a"/> for the magnified shape: where the flattened tread ends up.
    /// With no compression it is the outer radius.
    /// </summary>
    public static float GroundDepth(in TireShapeParameters shape, in TireVisualGeometry geometry, float a)
    {
        if (!shape.Enabled) return geometry.OuterRadius;
        TireShapeParameters drawn = Magnify(shape, geometry);
        return geometry.OuterRadius - drawn.Radial - a * MathF.Tan(drawn.GroundInclinationRad);
    }
}
