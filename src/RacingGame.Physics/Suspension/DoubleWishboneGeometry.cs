using System.Numerics;

namespace RacingGame.Physics.Suspension;

/// <summary>Anchor points of one double-wishbone corner, left side, vehicle geometric frame (ISO 8855: +X forward, +Y left,
/// +Z up), in metres, at the rest pose. Wishbones are massless rigid triangles with perfect ball joints.</summary>
internal sealed record DoubleWishboneGeometry
{
    /// <summary>Two chassis pivots of the upper wishbone (they define its rotation axis).</summary>
    public required Vector3 UpperInner0 { get; init; }
    public required Vector3 UpperInner1 { get; init; }
    public required Vector3 UpperOuter { get; init; }
    public required Vector3 LowerInner0 { get; init; }
    public required Vector3 LowerInner1 { get; init; }
    public required Vector3 LowerOuter { get; init; }
    /// <summary>Rack end (moves along +Y with the rack travel; fixed for a rear toe link).</summary>
    public required Vector3 TieRodInner { get; init; }
    public required Vector3 TieRodOuter { get; init; }
    public required Vector3 WheelCenter { get; init; }
    /// <summary>Wheel spin axis at rest, pointing outwards (static camber and toe come from it).</summary>
    public Vector3 WheelAxis { get; init; } = Vector3.UnitY;
    /// <summary>Chassis end of the coil-over, and its end on the lower wishbone.</summary>
    public required Vector3 SpringInner { get; init; }
    public required Vector3 SpringOuter { get; init; }
    /// <summary>Anti-roll link end on the lower wishbone.</summary>
    public required Vector3 AntiRollOuter { get; init; }
    /// <summary>Unloaded wheel radius, used to place the nominal contact point under the wheel centre.</summary>
    public float WheelRadiusMeters { get; init; } = 0.33f;

    internal void Validate()
    {
        (string, Vector3)[] points =
        [
            (nameof(UpperInner0), UpperInner0), (nameof(UpperInner1), UpperInner1), (nameof(UpperOuter), UpperOuter),
            (nameof(LowerInner0), LowerInner0), (nameof(LowerInner1), LowerInner1), (nameof(LowerOuter), LowerOuter),
            (nameof(TieRodInner), TieRodInner), (nameof(TieRodOuter), TieRodOuter), (nameof(WheelCenter), WheelCenter),
            (nameof(WheelAxis), WheelAxis), (nameof(SpringInner), SpringInner), (nameof(SpringOuter), SpringOuter), (nameof(AntiRollOuter), AntiRollOuter)
        ];
        foreach ((string name, Vector3 p) in points)
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) throw new ArgumentException($"point {name} non fini");
        if (!(WheelRadiusMeters > 0.05f && WheelRadiusMeters < 1f)) throw new ArgumentException("rayon de roue hors de ]0,05 ; 1[ m");
        if (WheelAxis.LengthSquared() < 1e-6f) throw new ArgumentException("axe de roue nul");
        CheckArm("triangle supérieur", UpperInner0, UpperInner1, UpperOuter);
        CheckArm("triangle inférieur", LowerInner0, LowerInner1, LowerOuter);
        if (Vector3.Distance(UpperOuter, LowerOuter) < 0.05f) throw new ArgumentException("rotules de pivot à moins de 5 cm");
        if (Vector3.Distance(TieRodInner, TieRodOuter) < 0.05f) throw new ArgumentException("biellette de direction de moins de 5 cm");
    }

    private static void CheckArm(string name, Vector3 inner0, Vector3 inner1, Vector3 outer)
    {
        Vector3 axis = inner1 - inner0;
        if (axis.Length() < 0.05f) throw new ArgumentException($"{name} : pivots à moins de 5 cm");
        Vector3 axisDirection = Vector3.Normalize(axis);
        Vector3 radial = outer - inner0 - Vector3.Dot(outer - inner0, axisDirection) * axisDirection;
        if (radial.Length() < 0.05f) throw new ArgumentException($"{name} : rotule extérieure à moins de 5 cm de l'axe de pivot");
    }
}

/// <summary>Grid of the precomputed tables: nodes at multiples of the step, the rest pose (0, 0) always a node.</summary>
/// <param name="CompressionMeters">Bump travel covered (wheel centre rising relative to the chassis).</param>
/// <param name="ExtensionMeters">Rebound travel covered.</param>
/// <param name="TravelStepMeters">Node spacing along the travel.</param>
/// <param name="RackLimitMeters">Rack travel covered on each side (0 = fixed rack, one column).</param>
/// <param name="RackStepMeters">Node spacing along the rack.</param>
internal sealed record KinematicsGrid(float CompressionMeters = 0.08f, float ExtensionMeters = 0.08f, float TravelStepMeters = 0.005f,
    float RackLimitMeters = 0f, float RackStepMeters = 0.005f)
{
    internal void Validate()
    {
        if (!(CompressionMeters > 0f && CompressionMeters <= 0.5f && ExtensionMeters > 0f && ExtensionMeters <= 0.5f))
            throw new ArgumentException("débattement de table hors de ]0 ; 0,5] m");
        if (!(TravelStepMeters >= 0.0005f && TravelStepMeters <= 0.05f)) throw new ArgumentException("pas de débattement hors de [0,5 mm ; 5 cm]");
        if (!(RackLimitMeters >= 0f && RackLimitMeters <= 0.3f)) throw new ArgumentException("butée de crémaillère hors de [0 ; 0,3] m");
        if (RackLimitMeters > 0f && !(RackStepMeters >= 0.0005f && RackStepMeters <= 0.05f)) throw new ArgumentException("pas de crémaillère hors de [0,5 mm ; 5 cm]");
    }
}
