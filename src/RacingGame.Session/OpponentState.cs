using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

/// <summary>Pose and wheel motion of an opponent car at the last completed step. A wheel value the solver does not publish is zero.</summary>
public readonly record struct OpponentState(
    Vector3 PositionMeters, Quaternion Orientation, Vector3 LinearVelocityMps,
    Vector4 WheelSpeedsRadPerSec, Vector4 WheelSteerRad, Vector4 SuspensionMeters)
{
    /// <summary>Water spray rate of each wheel (front left, front right, rear left, rear right), kg/s; zero without contact.</summary>
    public Vector4 WaterSprayKgPerS { get; init; }
    /// <summary>Water depth under each wheel, m; zero without contact.</summary>
    public Vector4 WaterDepthMeters { get; init; }
    /// <summary>Share of the wheels in contact off the tarmac, in [0, 1].</summary>
    public float OffRoadShare01 { get; init; }
    public bool WetTarmac { get; init; }
    /// <summary>Brake light of the opponent (lit when the brake command is above 0.06).</summary>
    public bool BrakeLightOn { get; init; }
    /// <summary>Permanent crush of each zone (m); zero without a damage model.</summary>
    public DamageZoneValues CrushMeters { get; init; }
    /// <summary>Bit i = wheel i broken off.</summary>
    public byte BrokenWheelMask { get; init; }
    public bool SplitterDetached { get; init; }
    public bool WingDetached { get; init; }

    /// <summary>Same value in every field. The built-in equality is invalid on <see cref="DamageZoneValues"/>, so the generated
    /// equality delegates here.</summary>
    public readonly bool SameAs(in OpponentState other) =>
        PositionMeters == other.PositionMeters && Orientation == other.Orientation &&
        LinearVelocityMps == other.LinearVelocityMps && WheelSpeedsRadPerSec == other.WheelSpeedsRadPerSec &&
        WheelSteerRad == other.WheelSteerRad && SuspensionMeters == other.SuspensionMeters &&
        WaterSprayKgPerS == other.WaterSprayKgPerS && WaterDepthMeters == other.WaterDepthMeters &&
        OffRoadShare01 == other.OffRoadShare01 && WetTarmac == other.WetTarmac && BrakeLightOn == other.BrakeLightOn &&
        CrushMeters.SameAs(other.CrushMeters) && BrokenWheelMask == other.BrokenWheelMask &&
        SplitterDetached == other.SplitterDetached && WingDetached == other.WingDetached;

    public readonly bool Equals(OpponentState other) => SameAs(in other);
    public override readonly int GetHashCode() => HashCode.Combine(PositionMeters, Orientation, BrokenWheelMask);

    public static OpponentState From(in VehicleFrame frame) => new(
        frame.State.PositionMeters, frame.State.Orientation, frame.State.LinearVelocityMps,
        frame.Presentation.WheelSpeedsRadPerSec ?? Vector4.Zero,
        frame.Presentation.WheelSteeringAnglesRad ?? Vector4.Zero,
        frame.Presentation.CompressionMeters ?? Vector4.Zero)
    {
        BrakeLightOn = frame.Presentation.BrakeLightOn is true,
        CrushMeters = frame.Presentation.Damage?.CrushMeters ?? default,
        BrokenWheelMask = frame.Presentation.Damage?.BrokenWheelMask ?? 0,
        SplitterDetached = frame.Presentation.Damage?.SplitterDetached ?? false,
        WingDetached = frame.Presentation.Damage?.WingDetached ?? false,
    };

    public static OpponentState From(in VehicleStepResult result) => new(
        result.State.PositionMeters, result.State.Orientation, result.State.LinearVelocityMps,
        result.WheelSpeedsRadPerSec ?? Vector4.Zero,
        result.WheelSteeringAnglesRad ?? Vector4.Zero,
        result.CompressionMeters ?? Vector4.Zero)
    {
        WaterSprayKgPerS = result.WaterSprayKgPerS,
        WaterDepthMeters = result.WaterDepthMeters,
        OffRoadShare01 = result.OffRoadShare01,
        WetTarmac = result.WetTarmac,
        BrakeLightOn = result.BrakeLightOn,
        CrushMeters = result.Damage?.CrushMeters ?? default,
        BrokenWheelMask = result.Damage?.BrokenWheelMask ?? 0,
        SplitterDetached = result.Damage?.SplitterDetached ?? false,
        WingDetached = result.Damage?.WingDetached ?? false,
    };
}

/// <summary>Fixed storage of <see cref="PhysicsSession.MaxOpponents"/> opponent states: no allocation, copied by value with the step.</summary>
[InlineArray(PhysicsSession.MaxOpponents)]
public struct OpponentStates
{
    private OpponentState _element0;

    /// <summary>Same state for every opponent; the built-in equality is invalid on an inline array.</summary>
    public readonly bool SameAs(in OpponentStates other)
    {
        for (int i = 0; i < PhysicsSession.MaxOpponents; i++)
            if (!this[i].SameAs(in other[i])) return false;
        return true;
    }
}
