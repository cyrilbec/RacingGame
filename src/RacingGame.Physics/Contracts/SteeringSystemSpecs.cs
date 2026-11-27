namespace RacingGame.Physics.Contracts;

/// <summary>
/// Mechanics of the steering system of the vehicle, seen from the steering wheel (<c>physics.steering.system</c>). Every field is
/// optional in the manifest. All zero except the rack stop means no mechanics: the wheel feels the column torque alone.
/// The force feedback processor computes the resulting torque from the angle of the base (it has it at the send rate); the solver
/// does not use these values.
/// </summary>
public readonly record struct SteeringSystemSpecs
{
    public SteeringSystemSpecs() { }

    /// <summary>
    /// Inertia brought to the steering wheel (road wheels about their pivots divided by the squared steering ratio, rack, column),
    /// without the rim of the base, which the base supplies itself, in kg·m². Default 0.
    /// </summary>
    public float InertiaKgM2 { get; init; }
    /// <summary>Coulomb friction of the rack and of the column, at the steering wheel, in N·m. Default 0.</summary>
    public float FrictionNm { get; init; }
    /// <summary>Viscous damping of the assistance and of the rack, at the steering wheel, in N·m per rad/s. Default 0.</summary>
    public float DampingNmsPerRad { get; init; }
    /// <summary>Rotation past the vehicle lock over which the rack stop rises to the output ceiling, in radians. 0 disables it. Default 0.06.</summary>
    public float RackStopRampRadians { get; init; } = 0.06f;
    /// <summary>Damping added past the vehicle lock, against rebound at the stop, in N·m per rad/s. Default 2.</summary>
    public float RackStopDampingNmsPerRad { get; init; } = 2f;

    internal bool IsValid => InRange(InertiaKgM2, 0f, 1f) && InRange(FrictionNm, 0f, 5f) && InRange(DampingNmsPerRad, 0f, 20f) &&
        InRange(RackStopRampRadians, 0f, 1f) && InRange(RackStopDampingNmsPerRad, 0f, 20f);

    private static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}
