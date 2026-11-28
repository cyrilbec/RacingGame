using System.Numerics;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Contracts;

/// <summary>
/// Anchor points of one double-wishbone corner (<c>physics.suspension.front|rear.kinematics</c>), left side, vehicle geometric
/// frame (ISO 8855, origin at the axle midpoint on the nominal ground plane), in metres, at the rest pose (static ride height).
/// The solver derives the wheel path, the wheel orientation and the lever ratios from them (plan 08).
/// With this block the spring, damper (including the hydraulic stops) and anti-roll rates of the axle are rates at the
/// coil-over and at the bar link, and the wheel travel they act on is the static ride height plus the table travel.
/// </summary>
public sealed record SuspensionKinematicsSpecs
{
    public const string DoubleWishbone = "doubleWishbone";
    /// <summary>Largest lateral gap tolerated between the wheel centre of the block and the track of the vehicle (m).</summary>
    internal const float TrackToleranceMeters = 0.05f;

    public string Type { get; init; } = DoubleWishbone;
    public Vector3 UpperInner0 { get; init; }
    public Vector3 UpperInner1 { get; init; }
    public Vector3 UpperOuter { get; init; }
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
    /// <summary>Rack travel per radian of steering wheel (m/rad); used by the steering of plan 08, prompt 04.</summary>
    public float RackTravelPerSteeringRadian { get; init; }
    /// <summary>Rack stop (m, each side); 0 = fixed rack.</summary>
    public float RackTravelLimitMeters { get; init; }

    internal DoubleWishboneGeometry ToGeometry(float wheelRadiusMeters) => new()
    {
        UpperInner0 = UpperInner0, UpperInner1 = UpperInner1, UpperOuter = UpperOuter,
        LowerInner0 = LowerInner0, LowerInner1 = LowerInner1, LowerOuter = LowerOuter,
        TieRodInner = TieRodInner, TieRodOuter = TieRodOuter, WheelCenter = WheelCenter, WheelAxis = WheelAxis,
        SpringInner = SpringInner, SpringOuter = SpringOuter, AntiRollOuter = AntiRollOuter, WheelRadiusMeters = wheelRadiusMeters
    };

    internal bool IsValid(float wheelRadiusMeters, float halfTrackMeters)
    {
        if (Type != DoubleWishbone) return false;
        if (!float.IsFinite(RackTravelPerSteeringRadian) || RackTravelPerSteeringRadian < 0f ||
            !(RackTravelLimitMeters is >= 0f and <= 0.3f)) return false;
        if (MathF.Abs(WheelCenter.Y - halfTrackMeters) > TrackToleranceMeters) return false;
        try { ToGeometry(wheelRadiusMeters).Validate(); }
        catch (ArgumentException) { return false; }
        return true;
    }
}
