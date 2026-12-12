using System.Numerics;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Contracts;

/// <summary>Rocker of a pushrod or pullrod suspension (chassis pivot axis, rod ends, spring end), rest pose, left side.</summary>
public sealed record SuspensionRockerSpecs
{
    public Vector3 Pivot0 { get; init; }
    public Vector3 Pivot1 { get; init; }
    /// <summary>Rod end carried by the lower arm (double wishbone) or by the upright, and its end on the rocker.</summary>
    public Vector3 PushrodOuter { get; init; }
    public Vector3 PushrodEnd { get; init; }
    /// <summary>Rocker end of the coil-over; its chassis end is <c>SpringInner</c> of the corner.</summary>
    public Vector3 SpringEnd { get; init; }
}

/// <summary>
/// Anchor points of one corner (double wishbone, MacPherson or multi-link) (<c>physics.suspension.front|rear.kinematics</c>), left side, vehicle geometric
/// frame (ISO 8855, origin at the axle midpoint on the nominal ground plane), in metres, at the rest pose (static ride height).
/// The solver derives the wheel path, the wheel orientation and the lever ratios from them.
/// With this block the spring, damper (including the hydraulic stops) and anti-roll rates of the axle are rates at the
/// coil-over and at the bar link, and the wheel travel they act on is the static ride height plus the table travel.
/// </summary>
public sealed record SuspensionKinematicsSpecs
{
    public const string DoubleWishbone = "doubleWishbone";
    /// <summary>Strut: <c>UpperInner0 = UpperInner1</c> is the top mount, <c>UpperOuter</c> a point of the strut axis on the upright.</summary>
    public const string MacPherson = "macPherson";
    /// <summary>Five rods: four links with their own outer ends (<c>UpperOuter</c>, <c>UpperOuter1</c>, <c>LowerOuter</c>, <c>LowerOuter1</c>) and the tie rod.</summary>
    public const string MultiLink = "multiLink";
    /// <summary>Largest lateral gap tolerated between the wheel centre of the block and the track of the vehicle (m).</summary>
    internal const float TrackToleranceMeters = 0.05f;

    public string Type { get; init; } = DoubleWishbone;
    public Vector3 UpperInner0 { get; init; }
    public Vector3 UpperInner1 { get; init; }
    public Vector3 UpperOuter { get; init; }
    /// <summary>Second outer ends of the upper and lower links (multi-link only).</summary>
    public Vector3? UpperOuter1 { get; init; }
    public Vector3? LowerOuter1 { get; init; }
    /// <summary>Rocker driving the coil-over (pushrod or pullrod), else the coil-over acts on <c>SpringOuter</c>.</summary>
    public SuspensionRockerSpecs? Rocker { get; init; }
    public Vector3 LowerInner0 { get; init; }
    public Vector3 LowerInner1 { get; init; }
    public Vector3 LowerOuter { get; init; }
    /// <summary>Rack end of the tie rod (front) or fixed toe-link end (rear).</summary>
    public Vector3 TieRodInner { get; init; }
    public Vector3 TieRodOuter { get; init; }
    public Vector3 WheelCenter { get; init; }
    /// <summary>Wheel spin axis at rest, pointing outwards; it carries the static camber and toe. Default: the lateral axis.</summary>
    public Vector3 WheelAxis { get; init; } = Vector3.UnitY;
    public Vector3 SpringInner { get; init; }
    public Vector3 SpringOuter { get; init; }
    public Vector3 AntiRollOuter { get; init; }
    /// <summary>Rack travel per radian of steering wheel (m/rad); used by the rack steering.</summary>
    public float RackTravelPerSteeringRadian { get; init; }
    /// <summary>Rack stop (m, each side); 0 = fixed rack.</summary>
    public float RackTravelLimitMeters { get; init; }

    /// <summary>Linked axle (twist beam or rigid axle) the two wheels of this axle belong to; null = independent wheels.</summary>
    internal LinkedAxleSpecs? Linked { get; init; }

    internal DoubleWishboneGeometry ToGeometry(float wheelRadiusMeters) => new()
    {
        Kind = Type switch { MacPherson => LinkageKind.MacPherson, MultiLink => LinkageKind.MultiLink, _ => LinkageKind.DoubleWishbone },
        UpperOuter1 = UpperOuter1, LowerOuter1 = LowerOuter1,
        Rocker = Rocker is null ? null : new RockerGeometry
        {
            Pivot0 = Rocker.Pivot0, Pivot1 = Rocker.Pivot1, PushrodOuter = Rocker.PushrodOuter, PushrodEnd = Rocker.PushrodEnd,
            SpringEnd = Rocker.SpringEnd
        },
        UpperInner0 = UpperInner0, UpperInner1 = UpperInner1, UpperOuter = UpperOuter,
        LowerInner0 = LowerInner0, LowerInner1 = LowerInner1, LowerOuter = LowerOuter,
        TieRodInner = TieRodInner, TieRodOuter = TieRodOuter, WheelCenter = WheelCenter, WheelAxis = WheelAxis,
        SpringInner = SpringInner, SpringOuter = SpringOuter, AntiRollOuter = AntiRollOuter, WheelRadiusMeters = wheelRadiusMeters
    };

    internal bool IsValid(float wheelRadiusMeters, float halfTrackMeters)
    {
        if (Type is not (DoubleWishbone or MacPherson or MultiLink)) return false;
        if (!float.IsFinite(RackTravelPerSteeringRadian) || RackTravelPerSteeringRadian < 0f ||
            !(RackTravelLimitMeters is >= 0f and <= 0.3f)) return false;
        if (MathF.Abs(WheelCenter.Y - halfTrackMeters) > TrackToleranceMeters) return false;
        try { ToGeometry(wheelRadiusMeters).Validate(); }
        catch (ArgumentException) { return false; }
        return true;
    }
}
