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

    public static OpponentState From(in VehicleFrame frame) => new(
        frame.State.PositionMeters, frame.State.Orientation, frame.State.LinearVelocityMps,
        frame.Presentation.WheelSpeedsRadPerSec ?? Vector4.Zero,
        frame.Presentation.WheelSteeringAnglesRad ?? Vector4.Zero,
        frame.Presentation.CompressionMeters ?? Vector4.Zero);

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
    };
}

/// <summary>Fixed storage of <see cref="PhysicsSession.MaxOpponents"/> opponent states: no allocation, copied by value with the step.</summary>
[InlineArray(PhysicsSession.MaxOpponents)]
public struct OpponentStates : IEquatable<OpponentStates>
{
    private OpponentState _element0;

    public bool Equals(OpponentStates other) =>
        MemoryMarshal.CreateReadOnlySpan(ref _element0, PhysicsSession.MaxOpponents)
            .SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref other._element0, PhysicsSession.MaxOpponents));

    public override bool Equals(object? obj) => obj is OpponentStates other && Equals(other);

    public override int GetHashCode() => _element0.GetHashCode();
}
