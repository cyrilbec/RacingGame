using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

/// <summary>Forces normalized by the peak friction force on each axis and brush saturation lambda
/// (lambda = 1 when the whole contact patch slides).</summary>
public readonly record struct BrushForce(float X, float Y, float Saturation);

/// <summary>Combined-slip brush tire model used by <see cref="VehicleSimulator"/>. Stateless and allocation-free:
/// the solver scales the result by mu Fz, adds the carcass relaxation and the static patch model.</summary>
public static class BrushTireModel
{
    /// <summary>Initial brush slope: 3 / kappa*.</summary>
    internal static float LongitudinalSlope(in SurfacePhysicsProfile profile, bool braking) =>
        3f / LongitudinalSaturationSlip(profile, braking);

    /// <summary>Initial brush slope: 3 / tan(alpha*).</summary>
    internal static float LateralSlope(in SurfacePhysicsProfile profile) =>
        3f / MathF.Tan(MathF.Max(profile.PeakSlipAngleRadians, 0.01f));

    /// <summary>Slip ratio at which the longitudinal brush saturates (kappa*), from the slip curve or the
    /// initial stiffness C = 3 mu / kappa*.</summary>
    public static float LongitudinalSaturationSlip(in SurfacePhysicsProfile profile, bool braking)
    {
        if (braking && profile.BrakeSlip is { } brake) return brake.PeakSlipRatio;
        if (!braking && profile.TractionSlip is { } traction) return traction.PeakSlipRatio;
        return Math.Clamp(3f * profile.LongitudinalGrip / VehicleSimulator.SlipStiffness(profile), 0.02f, 1f);
    }

    /// <summary>Combined-slip brush model with a parabolic pressure distribution. Returns forces normalized by
    /// the peak friction force on each axis (X along slip, Y along side slip) and the saturation lambda
    /// (lambda = 1 when the whole patch slides). Past saturation, friction falls toward its sliding value with
    /// the excess sliding speed.</summary>
    public static BrushForce Evaluate(in SurfacePhysicsProfile profile, float slip, bool braking,
        float sideSlip, float slideSpeed)
    {
        float ux = slip / LongitudinalSaturationSlip(profile, braking);
        float uy = sideSlip / MathF.Tan(MathF.Max(profile.PeakSlipAngleRadians, 0.01f));
        float lambda = MathF.Sqrt(ux * ux + uy * uy);
        if (lambda < 1e-6f) return new BrushForce(3f * ux, 3f * uy, lambda);
        float magnitude;
        if (lambda < 1f)
        {
            magnitude = lambda * (3f - 3f * lambda + lambda * lambda);
        }
        else
        {
            float lateralKinetic = profile.LateralSlidingGripFraction > 0f ? profile.LateralSlidingGripFraction : 0.7f;
            float longitudinalKinetic = braking
                ? profile.BrakeSlip?.LockedGripFraction ?? lateralKinetic
                : profile.TractionSlip?.SpinningGripFraction ?? lateralKinetic;
            float alongX = ux * ux / (lambda * lambda);
            float kinetic = float.Lerp(lateralKinetic, longitudinalKinetic, alongX);
            float scale = profile.SlidingVelocityScaleMps > 0f ? profile.SlidingVelocityScaleMps : 4f;
            float excessSlide = slideSpeed * (1f - 1f / lambda);
            magnitude = kinetic + (1f - kinetic) * MathF.Exp(-excessSlide / scale);
        }
        return new BrushForce(magnitude * ux / lambda, magnitude * uy / lambda, lambda);
    }

    /// <summary>Pneumatic trail relative to its zero-slip value for a parabolic brush:
    /// t/t0 = 3 (1-l)^3 / (3 - 3l + l^2) with l = lambda^exponent, blended toward the sliding fraction.</summary>
    public static float TrailShape(float saturation, float exponent, float slidingFraction)
    {
        float shaped = MathF.Pow(Math.Clamp(saturation, 0f, 1f), exponent);
        float adhesion = 1f - shaped;
        float adhesionTrail = 3f * adhesion * adhesion * adhesion / (3f - 3f * shaped + shaped * shaped);
        return adhesionTrail + slidingFraction * TireGripMath.SmoothUnit(saturation);
    }
}
