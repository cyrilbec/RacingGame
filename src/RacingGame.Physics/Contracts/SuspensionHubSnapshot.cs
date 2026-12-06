using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Contracts;

/// <summary>Pose of one suspension corner in the chassis frame (X forward, Y left, Z up, metres), read-only copy of what the solver
/// computes, for the suspension hub drawing. Without a <c>kinematics</c> block (<see cref="Guided"/> false) the wheel slides
/// on the vertical axis of the chassis and only the wheel, the contact and the spring top are filled.</summary>
public struct SuspensionHubWheel
{
    public bool Guided;
    public Vector3 WheelCenter, Contact;
    /// <summary>Spin axis pointing outwards (left wheels towards +Y, right wheels towards -Y), including the steering of the wheel.</summary>
    public Vector3 WheelAxis;
    public Vector3 UpperInner0, UpperInner1, UpperOuter, LowerInner0, LowerInner1, LowerOuter;
    /// <summary>Rack end (moves with the rack) and outer end on the upright.</summary>
    public Vector3 TieRodInner, TieRodOuter;
    /// <summary>Chassis end and wishbone end of the coil-over.</summary>
    public Vector3 SpringInner, SpringOuter;
    /// <summary>Height of the roll centre above the chassis origin (m, on the centreline); NaN when unavailable.</summary>
    public float RollCenterHeightMeters;
    public float CompressionMeters;
    /// <summary>Compression over the suspension travel: 0 at full droop, 1 on the bump stop.</summary>
    public float Compression01;
    /// <summary>Yaw of the wheel (rad, positive to the left).</summary>
    public float SteeringRad;

    public static SuspensionHubWheel Lerp(in SuspensionHubWheel a, in SuspensionHubWheel b, float t)
    {
        return new SuspensionHubWheel
        {
            Guided = b.Guided,
            WheelCenter = Vector3.Lerp(a.WheelCenter, b.WheelCenter, t), Contact = Vector3.Lerp(a.Contact, b.Contact, t),
            WheelAxis = Vector3.Lerp(a.WheelAxis, b.WheelAxis, t),
            UpperInner0 = b.UpperInner0, UpperInner1 = b.UpperInner1, LowerInner0 = b.LowerInner0, LowerInner1 = b.LowerInner1,
            UpperOuter = Vector3.Lerp(a.UpperOuter, b.UpperOuter, t), LowerOuter = Vector3.Lerp(a.LowerOuter, b.LowerOuter, t),
            TieRodInner = Vector3.Lerp(a.TieRodInner, b.TieRodInner, t), TieRodOuter = Vector3.Lerp(a.TieRodOuter, b.TieRodOuter, t),
            SpringInner = b.SpringInner, SpringOuter = Vector3.Lerp(a.SpringOuter, b.SpringOuter, t),
            RollCenterHeightMeters = float.Lerp(a.RollCenterHeightMeters, b.RollCenterHeightMeters, t),
            CompressionMeters = float.Lerp(a.CompressionMeters, b.CompressionMeters, t),
            Compression01 = float.Lerp(a.Compression01, b.Compression01, t),
            SteeringRad = float.Lerp(a.SteeringRad, b.SteeringRad, t)
        };
    }
}

[InlineArray(4)]
public struct SuspensionHubWheels
{
    private SuspensionHubWheel _element0;

    /// <summary>Same value for every wheel; the built-in equality is invalid on an inline array.</summary>
    public readonly bool SameAs(in SuspensionHubWheels other)
    {
        for (int i = 0; i < 4; i++)
            if (!this[i].Equals(other[i])) return false;
        return true;
    }

    public override readonly bool Equals(object? obj)
    {
        if (obj is not SuspensionHubWheels other) return false;
        for (int i = 0; i < 4; i++)
            if (!this[i].Equals(other[i])) return false;
        return true;
    }

    public override readonly int GetHashCode()
    {
        HashCode hash = new();
        for (int i = 0; i < 4; i++) hash.Add(this[i]);
        return hash.ToHashCode();
    }
}

/// <summary>Suspension of the four corners, ordered front-left, front-right, rear-left, rear-right.</summary>
public struct SuspensionHubSnapshot
{
    public SuspensionHubWheels Wheels;
    /// <summary>Rack travel (m, positive for a left turn); zero without rack steering.</summary>
    public float RackMeters;
    public float WheelRadiusMeters, TireHalfWidthMeters;

    /// <summary>Same value in every field; the built-in equality is invalid because of the inline array.</summary>
    public readonly bool SameAs(in SuspensionHubSnapshot other) =>
        Wheels.SameAs(in other.Wheels) && RackMeters == other.RackMeters &&
        WheelRadiusMeters == other.WheelRadiusMeters && TireHalfWidthMeters == other.TireHalfWidthMeters;

    public static SuspensionHubSnapshot Lerp(in SuspensionHubSnapshot a, in SuspensionHubSnapshot b, float t)
    {
        SuspensionHubSnapshot result = b;
        for (int wheel = 0; wheel < 4; wheel++)
            result.Wheels[wheel] = SuspensionHubWheel.Lerp(in a.Wheels[wheel], in b.Wheels[wheel], t);
        result.RackMeters = float.Lerp(a.RackMeters, b.RackMeters, t);
        return result;
    }
}
