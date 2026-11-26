namespace RacingGame.Physics.Contracts;

/// <summary>Contact-patch forces normalized by the peak friction force on each axis (mu Fz, before thermal, load and
/// surface scaling). <see cref="Saturation"/> is 0 at rest and 1 when the whole patch slides.</summary>
public readonly record struct NormalizedTireForce(float X, float Y, float Saturation);

/// <summary>
/// The force law of one contact-patch element: slip in, normalized force out. The solver owns everything around it
/// (load, grip scaling, temperature, carcass relaxation, static patch, heat); a model replaces only this seam, so two
/// models can run the same headless scenario side by side. Implementations must be stateless or own their state without
/// allocating, and be callable from the physics thread at every step.
/// </summary>
public interface ITireForceModel
{
    /// <summary>Initial longitudinal stiffness per unit of friction-limited load, dFx / dslip / (mu Fz), at zero slip.</summary>
    float LongitudinalSlope(in SurfacePhysicsProfile profile, bool braking);

    /// <summary>Initial lateral stiffness per unit of friction-limited load, dFy / dtan(alpha) / (mu Fz), at zero slip.</summary>
    float LateralSlope(in SurfacePhysicsProfile profile);

    /// <summary>Combined-slip force. <paramref name="slip"/> is the longitudinal slip ratio, <paramref name="sideSlip"/> the
    /// tangent of the effective slip angle, <paramref name="slideSpeed"/> the sliding speed of the tread in m/s.</summary>
    NormalizedTireForce Evaluate(in SurfacePhysicsProfile profile, float slip, bool braking, float sideSlip, float slideSpeed);

    /// <summary>Pneumatic trail relative to its zero-slip value (1 at rest) as a function of <see cref="NormalizedTireForce.Saturation"/>.</summary>
    float TrailShape(float saturation, float exponent, float slidingFraction);
}
