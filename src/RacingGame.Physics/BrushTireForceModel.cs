using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary><see cref="ITireForceModel"/> of the combined-slip brush model (<see cref="BrushTireModel"/>), the default of
/// <see cref="VehicleSimulator"/>. Stateless: one shared instance.</summary>
public sealed class BrushTireForceModel : ITireForceModel
{
    public static BrushTireForceModel Instance { get; } = new();

    private BrushTireForceModel() { }

    /// <summary>Initial brush slope: 3 / kappa*.</summary>
    public float LongitudinalSlope(in SurfacePhysicsProfile profile, bool braking) =>
        3f / BrushTireModel.LongitudinalSaturationSlip(profile, braking);

    /// <summary>Initial brush slope: 3 / tan(alpha*).</summary>
    public float LateralSlope(in SurfacePhysicsProfile profile) =>
        3f / MathF.Tan(MathF.Max(profile.PeakSlipAngleRadians, 0.01f));

    public NormalizedTireForce Evaluate(in SurfacePhysicsProfile profile, float slip, bool braking, float sideSlip, float slideSpeed)
    {
        BrushForce brush = BrushTireModel.Evaluate(profile, slip, braking, sideSlip, slideSpeed);
        return new NormalizedTireForce(brush.X, brush.Y, brush.Saturation);
    }

    public float TrailShape(float saturation, float exponent, float slidingFraction) =>
        BrushTireModel.TrailShape(saturation, exponent, slidingFraction);
}
