using System.Numerics;
using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Contracts;

/// <summary>One tyre on the ground at the end of a step; all zero without contact.</summary>
public struct WheelContactSample
{
    public float LoadNewtons, LongitudinalForceNewtons, LateralForceNewtons;
    /// <summary>Speed of the tread over the road, longitudinal and lateral slip combined (m/s).</summary>
    public float SlideMps;
    /// <summary>Speed at which the tread runs through the contact patch (m/s, unsigned).</summary>
    public float TreadMps;
    /// <summary>Share of the contact patch that slides, from 0 to 1.</summary>
    public float Sliding01;
    public float TreadTemperatureC, WaterDepthMeters;
    /// <summary>Shares of the contact patch: paved (kerb included), grass, gravel, sand and dirt.</summary>
    public float Paved01, Grass01, Gravel01, Sand01;
}

[InlineArray(Count)]
public struct WheelContactSamples
{
    public const int Count = 4;
    private WheelContactSample _first;
}

/// <summary>What the body touches: a barrier, the ground, or something that pushes the car from outside (another car, a movable object, a tyre wall).</summary>
public enum BodyContactKind : byte { Obstacle, Ground, External }

/// <summary>Contacts of one body zone with one kind of surface since the previous sample.</summary>
public struct BodyContactSample
{
    public DamageZone Zone;
    public BodyContactKind Kind;
    public Vector3 PointMeters;
    /// <summary>Contact point in the body frame, from the axle midpoint on the ground.</summary>
    public Vector3 LocalPointMeters;
    public float NormalImpulseNs, FrictionImpulseNs;
    /// <summary>Largest speed at which the surfaces came together (m/s).</summary>
    public float ClosingMps;
    /// <summary>Sliding speed before the contact, averaged by impulse (m/s); zero for <see cref="BodyContactKind.External"/>, which does not know it.</summary>
    public float SlideMps;
}

[InlineArray(MaximumCount)]
public struct BodyContactSamples
{
    public const int MaximumCount = 8;
    private BodyContactSample _first;
}

/// <summary>Tyres and body contacts of one physics step, for what must follow them step by step (the contact sounds).</summary>
public struct ContactSample
{
    /// <summary>Attempt of the session, filled by the session.</summary>
    public long Attempt;
    public float SpeedMps;
    public int BodyCount;
    /// <summary>Front left, front right, rear left, rear right.</summary>
    public WheelContactSamples Wheels;
    public BodyContactSamples Bodies;
}

/// <summary>Optional: a solver that publishes its contacts at every step.</summary>
public interface IContactSource
{
    /// <summary>Reads the wheels of the last step and the body contacts since the previous call, then forgets the latter.</summary>
    void TakeContacts(out ContactSample sample);
}
