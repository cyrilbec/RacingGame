namespace RacingGame.Physics.Contracts;

/// <summary>Model-independent geometric state of one tire, in the wheel frame (X forward, Y left along the axle,
/// Z up in the wheel plane). Every tire model publishes this; the renderer reads nothing else.</summary>
/// <param name="InContact">True when the tire touches the ground.</param>
/// <param name="RadialDeflectionMeters">Radial compression of the tread at the centre of the contact patch (m, &gt;= 0).</param>
/// <param name="LateralDeflectionMeters">Offset of the contact patch relative to the rim plane along +Y (m, signed).
/// Positive when the ground pushes the tire to the left.</param>
/// <param name="LongitudinalDeflectionMeters">Offset of the contact patch relative to the hub along +X (m, signed).
/// Positive when the ground pushes the tire forward (traction).</param>
/// <param name="GroundInclinationRad">Inclination of the ground about the wheel's X axis (rad, signed).
/// Positive when the ground rises toward +Y. Includes camber relative to the ground.</param>
public readonly record struct TireDeformation(
    bool InContact,
    float RadialDeflectionMeters,
    float LateralDeflectionMeters,
    float LongitudinalDeflectionMeters,
    float GroundInclinationRad)
{
    public static TireDeformation Lerp(in TireDeformation a, in TireDeformation b, float t) => new(
        b.InContact,
        float.Lerp(a.RadialDeflectionMeters, b.RadialDeflectionMeters, t),
        float.Lerp(a.LateralDeflectionMeters, b.LateralDeflectionMeters, t),
        float.Lerp(a.LongitudinalDeflectionMeters, b.LongitudinalDeflectionMeters, t),
        float.Lerp(a.GroundInclinationRad, b.GroundInclinationRad, t));
}

/// <summary>Four tires ordered front-left, front-right, rear-left, rear-right.</summary>
public readonly record struct TireDeformationSet(
    TireDeformation FrontLeft, TireDeformation FrontRight, TireDeformation RearLeft, TireDeformation RearRight)
{
    public TireDeformation this[int wheel] => wheel switch
    {
        0 => FrontLeft,
        1 => FrontRight,
        2 => RearLeft,
        3 => RearRight,
        _ => throw new ArgumentOutOfRangeException(nameof(wheel))
    };

    public static TireDeformationSet Lerp(in TireDeformationSet a, in TireDeformationSet b, float t) => new(
        TireDeformation.Lerp(a.FrontLeft, b.FrontLeft, t),
        TireDeformation.Lerp(a.FrontRight, b.FrontRight, t),
        TireDeformation.Lerp(a.RearLeft, b.RearLeft, t),
        TireDeformation.Lerp(a.RearRight, b.RearRight, t));
}
