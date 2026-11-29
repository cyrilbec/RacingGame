using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

/// <summary><c>physics.suspension.front|rear.kinematics</c>: anchor points of a double-wishbone corner, left side, in metres
/// (points are <c>[x, y, z]</c>; <c>upperInner</c> and <c>lowerInner</c> hold the two chassis pivots of the arm).</summary>
public sealed class SuspensionKinematicsConfiguration
{
    public string Type { get; init; } = SuspensionKinematicsSpecs.DoubleWishbone;
    public float[][]? UpperInner { get; init; }
    public float[]? UpperOuter { get; init; }
    public float[][]? LowerInner { get; init; }
    public float[]? LowerOuter { get; init; }
    public float[]? TieRodInner { get; init; }
    public float[]? TieRodOuter { get; init; }
    public float[]? WheelCenter { get; init; }
    public float[]? WheelAxis { get; init; }
    public float[]? SpringInner { get; init; }
    public float[]? SpringOuter { get; init; }
    public float[]? AntiRollOuter { get; init; }
    public float RackTravelPerSteeringRadian { get; init; }
    public float RackTravelLimitMeters { get; init; }

    internal SuspensionKinematicsSpecs ToSpec() => new()
    {
        Type = Type,
        UpperInner0 = Pivot(UpperInner, 0, nameof(UpperInner)), UpperInner1 = Pivot(UpperInner, 1, nameof(UpperInner)),
        UpperOuter = Point(UpperOuter, nameof(UpperOuter)),
        LowerInner0 = Pivot(LowerInner, 0, nameof(LowerInner)), LowerInner1 = Pivot(LowerInner, 1, nameof(LowerInner)),
        LowerOuter = Point(LowerOuter, nameof(LowerOuter)),
        TieRodInner = Point(TieRodInner, nameof(TieRodInner)), TieRodOuter = Point(TieRodOuter, nameof(TieRodOuter)),
        WheelCenter = Point(WheelCenter, nameof(WheelCenter)),
        WheelAxis = WheelAxis is null ? Vector3.UnitY : Point(WheelAxis, nameof(WheelAxis)),
        SpringInner = Point(SpringInner, nameof(SpringInner)), SpringOuter = Point(SpringOuter, nameof(SpringOuter)),
        AntiRollOuter = Point(AntiRollOuter, nameof(AntiRollOuter)),
        RackTravelPerSteeringRadian = RackTravelPerSteeringRadian, RackTravelLimitMeters = RackTravelLimitMeters
    };

    private static Vector3 Point(float[]? values, string name)
    {
        if (!MassComponentConfiguration.IsFiniteVector(values))
            throw new InvalidDataException($"physics.suspension.*.kinematics.{char.ToLowerInvariant(name[0])}{name[1..]} requires three finite coordinates [x, y, z].");
        return new(values![0], values[1], values[2]);
    }

    private static Vector3 Pivot(float[][]? values, int index, string name)
    {
        if (values is not { Length: 2 })
            throw new InvalidDataException($"physics.suspension.*.kinematics.{char.ToLowerInvariant(name[0])}{name[1..]} requires two chassis pivots [[x, y, z], [x, y, z]].");
        return Point(values[index], name);
    }
}
