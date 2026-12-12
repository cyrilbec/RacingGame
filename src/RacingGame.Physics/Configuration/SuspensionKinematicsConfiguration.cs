using System.Numerics;
using System.Text.Json.Serialization;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

/// <summary><c>physics.suspension.front|rear.kinematics</c>: anchor points of a corner, left side, in metres (points are
/// <c>[x, y, z]</c>; <c>upperInner</c> and <c>lowerInner</c> hold the two chassis pivots of the arm). <c>type</c> is
/// <c>doubleWishbone</c> (default), <c>macPherson</c> (<c>strutTop</c> replaces <c>upperInner</c>, <c>upperOuter</c> is a point of the strut axis
/// on the upright) or <c>multiLink</c> (<c>upperOuter1</c> and <c>lowerOuter1</c> are the second outer ends). <c>rocker</c> adds a pushrod
/// or pullrod: the coil-over then runs from <c>springInner</c> to <c>rocker.springEnd</c>.</summary>
public sealed class SuspensionKinematicsConfiguration
{
    public string Type { get; set; } = SuspensionKinematicsSpecs.DoubleWishbone;
    public float[][]? UpperInner { get; init; }
    public float[]? UpperOuter { get; init; }
    [JsonInclude] internal float[]? UpperOuter1 { get; init; }
    [JsonInclude] internal float[]? LowerOuter1 { get; init; }
    [JsonInclude] internal float[]? StrutTop { get; init; }
    [JsonInclude] internal RockerConfiguration? Rocker { get; init; }
    [JsonInclude] internal LinkedAxleConfiguration? Linked { get; init; }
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
        UpperInner0 = Type == SuspensionKinematicsSpecs.MacPherson ? Point(StrutTop, nameof(StrutTop)) : Pivot(UpperInner, 0, nameof(UpperInner)),
        UpperInner1 = Type == SuspensionKinematicsSpecs.MacPherson ? Point(StrutTop, nameof(StrutTop)) : Pivot(UpperInner, 1, nameof(UpperInner)),
        UpperOuter = Point(UpperOuter, nameof(UpperOuter)),
        UpperOuter1 = Type == SuspensionKinematicsSpecs.MultiLink ? Point(UpperOuter1, nameof(UpperOuter1)) : null,
        LowerOuter1 = Type == SuspensionKinematicsSpecs.MultiLink ? Point(LowerOuter1, nameof(LowerOuter1)) : null,
        Rocker = Rocker?.ToSpec(), Linked = Linked?.ToSpec(),
        LowerInner0 = Pivot(LowerInner, 0, nameof(LowerInner)), LowerInner1 = Pivot(LowerInner, 1, nameof(LowerInner)),
        LowerOuter = Point(LowerOuter, nameof(LowerOuter)),
        TieRodInner = Point(TieRodInner, nameof(TieRodInner)), TieRodOuter = Point(TieRodOuter, nameof(TieRodOuter)),
        WheelCenter = Point(WheelCenter, nameof(WheelCenter)),
        WheelAxis = WheelAxis is null ? Vector3.UnitY : Point(WheelAxis, nameof(WheelAxis)),
        SpringInner = Point(SpringInner, nameof(SpringInner)), SpringOuter = Point(SpringOuter, nameof(SpringOuter)),
        AntiRollOuter = Point(AntiRollOuter, nameof(AntiRollOuter)),
        RackTravelPerSteeringRadian = RackTravelPerSteeringRadian, RackTravelLimitMeters = RackTravelLimitMeters
    };

    internal static Vector3 Point(float[]? values, string name)
    {
        if (!MassComponentConfiguration.IsFiniteVector(values))
            throw new InvalidDataException($"physics.suspension.*.kinematics.{char.ToLowerInvariant(name[0])}{name[1..]} requires three finite coordinates [x, y, z].");
        return new(values![0], values[1], values[2]);
    }

    internal static Vector3 Pivot(float[][]? values, int index, string name)
    {
        if (values is not { Length: 2 })
            throw new InvalidDataException($"physics.suspension.*.kinematics.{char.ToLowerInvariant(name[0])}{name[1..]} requires two chassis pivots [[x, y, z], [x, y, z]].");
        return Point(values[index], name);
    }
}

/// <summary><c>physics.suspension.*.kinematics.rocker</c> : chassis pivot axis (<c>pivot</c>, two points), rod ends and spring end.</summary>
public sealed class RockerConfiguration
{
    [JsonInclude] internal float[][]? Pivot { get; init; }
    [JsonInclude] internal float[]? PushrodOuter { get; init; }
    [JsonInclude] internal float[]? PushrodEnd { get; init; }
    [JsonInclude] internal float[]? SpringEnd { get; init; }

    internal SuspensionRockerSpecs ToSpec() => new()
    {
        Pivot0 = SuspensionKinematicsConfiguration.Pivot(Pivot, 0, "rocker.pivot"), Pivot1 = SuspensionKinematicsConfiguration.Pivot(Pivot, 1, "rocker.pivot"),
        PushrodOuter = SuspensionKinematicsConfiguration.Point(PushrodOuter, "rocker.pushrodOuter"),
        PushrodEnd = SuspensionKinematicsConfiguration.Point(PushrodEnd, "rocker.pushrodEnd"),
        SpringEnd = SuspensionKinematicsConfiguration.Point(SpringEnd, "rocker.springEnd")
    };
}

/// <summary><c>physics.suspension.*.kinematics.linked</c> : axle linked left/right. <c>kind</c> is <c>semiRigid</c> (twist beam:
/// <c>torsionStiffnessNmPerRad</c>, <c>maxTwistMeters</c>) or <c>rigid</c> (<c>axleMassKg</c>, <c>axleRollInertiaKgM2</c>, <c>guidance</c> =
/// <c>panhard</c> with <c>axleEndHeightMeters</c>, <c>bodyEndHeightMeters</c>, <c>rodLengthMeters</c>, or <c>watt</c> / <c>fourBar</c> with the pivot height in <c>bodyEndHeightMeters</c>).</summary>
public sealed class LinkedAxleConfiguration
{
    [JsonInclude] internal string Kind { get; init; } = "semiRigid";
    [JsonInclude] internal float TrackMeters { get; init; } = 1.5f;
    [JsonInclude] internal float TorsionStiffnessNmPerRad { get; init; }
    [JsonInclude] internal float MaxTwistMeters { get; init; }
    [JsonInclude] internal float AxleMassKg { get; init; }
    [JsonInclude] internal float AxleRollInertiaKgM2 { get; init; }
    [JsonInclude] internal string Guidance { get; init; } = "watt";
    [JsonInclude] internal float AxleEndHeightMeters { get; init; }
    [JsonInclude] internal float BodyEndHeightMeters { get; init; }
    [JsonInclude] internal float RodLengthMeters { get; init; } = 1f;

    internal Suspension.LinkedAxleSpecs ToSpec()
    {
        Suspension.LinkedAxleKind kind = Kind switch
        {
            "semiRigid" => Suspension.LinkedAxleKind.SemiRigid, "rigid" => Suspension.LinkedAxleKind.Rigid,
            _ => throw new InvalidDataException("physics.suspension.*.kinematics.linked.kind must be \"semiRigid\" or \"rigid\".")
        };
        Suspension.LateralGuidance guidance = Guidance switch
        {
            "panhard" => Suspension.LateralGuidance.Panhard, "watt" => Suspension.LateralGuidance.Watt, "fourBar" => Suspension.LateralGuidance.FourBar,
            _ => throw new InvalidDataException("physics.suspension.*.kinematics.linked.guidance must be \"panhard\", \"watt\" or \"fourBar\".")
        };
        Suspension.LinkedAxleSpecs spec = new()
        {
            Kind = kind, TrackMeters = TrackMeters, TorsionStiffnessNmPerRad = TorsionStiffnessNmPerRad, MaxTwistMeters = MaxTwistMeters,
            AxleMassKg = AxleMassKg, AxleRollInertiaKgM2 = AxleRollInertiaKgM2, Guidance = guidance, AxleEndHeightMeters = AxleEndHeightMeters,
            BodyEndHeightMeters = BodyEndHeightMeters, RodLengthMeters = RodLengthMeters
        };
        return spec.IsValid() ? spec : throw new InvalidDataException("physics.suspension.*.kinematics.linked has a value outside its range.");
    }
}
