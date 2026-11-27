namespace RacingGame.ForceFeedback;

/// <summary>
/// Force feedback processing for a direct drive base. Torques are physical N·m at the steering wheel.
/// </summary>
/// <param name="ReferenceTorqueNm">Maximum torque of the base, corresponding to a normalized command of one (12 for a Moza R12 V2).</param>
/// <param name="OutputLimit">Safety ceiling as a fraction of the reference torque, between zero and one. Not a compressor: a hard clamp.</param>
/// <param name="NominalGain">Steering weight: linear multiplier of the mixed physical torque at 100 percent global force (1 everywhere: setpoint = NominalGain × T).</param>
/// <param name="Sign">Output direction, either +1 or -1.</param>
/// <param name="FilterHertz">Optional low-pass of the mixed physical torque (user smoothing, 0 to 100 Hz), or zero (default) for no filtering.</param>
/// <param name="MaxSampleAgeSeconds">Maximum time a live sample may drive the actuator.</param>
/// <param name="GainRampSeconds">Time required to slew through the full global gain range.</param>
/// <param name="SoftLockRampRadians">
/// Wheel rotation past the vehicle lock over which the soft-lock torque rises to the ceiling, or zero to disable it.
/// </param>
/// <param name="LateralGain">Linear gain of the lateral component (<c>LateralNm</c>: lateral forces and aligning moments), 1 by default.</param>
/// <param name="VerticalGain">Linear gain of the vertical component (<c>VerticalNm</c>: load, relief, curbs, flat spot), 1 by default.</param>
/// <param name="LongitudinalGain">Linear gain of the longitudinal component (<c>LongitudinalNm</c>: braking, traction, lock-up, ABS), 1 by default.</param>
/// <param name="AngularVelocityFilterHertz">Cutoff of the filter on the wheel speed used by the steering mechanics of the vehicle.</param>
/// <param name="DirectDriveRevision">Version of the settings model. Profiles saved before it (belt-drive era: filter, 80 N·m reference) are reset to the direct drive defaults when loaded.</param>
/// <param name="SoftLockDampingNmsPerRad">Damping added beyond the vehicle lock, in N·m per rad/s, against rebound at the stop.</param>
/// <param name="DetailGain">Linear gain of the high band of the physical torque (above <paramref name="DetailCutoffHertz"/>; complementary filters, low band + high band = T), 1 by default.</param>
/// <param name="DetailCutoffHertz">Crossover between the low and the high band used by <paramref name="DetailGain"/>, in Hz.</param>
/// <param name="SteeringSystemGain">Gain of the steering mechanics of the vehicle (<c>physics.steering.system</c>: inertia, friction, damping), linear, 1 by default.</param>
public sealed record ForceFeedbackSettings(
    float ReferenceTorqueNm = 12f, float OutputLimit = 1f, float NominalGain = 0.19f, int Sign = 1,
    float FilterHertz = 0f, float MaxSampleAgeSeconds = 0.035f, float GainRampSeconds = 0.14f,
    float SoftLockRampRadians = 0.06f,
    float LateralGain = 1f, float VerticalGain = 1f, float LongitudinalGain = 1f,
    float AngularVelocityFilterHertz = 40f, float SoftLockDampingNmsPerRad = 2f,
    int DirectDriveRevision = ForceFeedbackSettings.CurrentRevision, float SteeringSystemGain = 1f,
    float DetailGain = 1f, float DetailCutoffHertz = 20f)
{
    /// <summary>Version of the settings model: 2 since the physical-torque sliders (lateral, vertical, longitudinal, mechanics, details).</summary>
    public const int CurrentRevision = 2;

    /// <summary>Restoring torque, in the solver's sign convention, for a rotation beyond the vehicle lock.</summary>
    public float SoftLockTorqueNm(float lockExcessRadians) => SoftLockTorqueNm(lockExcessRadians, SoftLockRampRadians);

    /// <summary>Same with the ramp of the rack stop of the vehicle (<c>physics.steering.system.rackStopRampRadians</c>).</summary>
    public float SoftLockTorqueNm(float lockExcessRadians, float rampRadians) =>
        rampRadians <= 0f || !float.IsFinite(lockExcessRadians) || lockExcessRadians == 0f ? 0f
            : -MathF.Sign(lockExcessRadians) * CeilingNm * MathF.Min(1f, MathF.Abs(lockExcessRadians) / rampRadians);

    public float CeilingNm => ReferenceTorqueNm * OutputLimit;
    public float FilterTimeConstantMs => FilterHertz > 0f ? 1000f / (2f * MathF.PI * FilterHertz) : 0f;

    public void Validate()
    {
        if (!float.IsFinite(ReferenceTorqueNm) || ReferenceTorqueNm is < 0.01f or > 10000f
            || !float.IsFinite(OutputLimit) || OutputLimit is < 0f or > 1f
            || !float.IsFinite(NominalGain) || NominalGain is < 0f or > 100f
            || Sign is not (1 or -1) || !float.IsFinite(FilterHertz) || FilterHertz is < 0f or > 100f
            || !float.IsFinite(MaxSampleAgeSeconds) || MaxSampleAgeSeconds is < 0.005f or > 0.1f
            || !float.IsFinite(GainRampSeconds) || GainRampSeconds is < 0f or > 5f
            || !float.IsFinite(SoftLockRampRadians) || SoftLockRampRadians is < 0f or > 1f
            || !InRange(LateralGain, 0f, 2f) || !InRange(VerticalGain, 0f, 3f) || !InRange(LongitudinalGain, 0f, 3f)
            || !InRange(AngularVelocityFilterHertz, 5f, 500f) || !InRange(SoftLockDampingNmsPerRad, 0f, 20f)
            || !InRange(SteeringSystemGain, 0f, 2f) || !InRange(DetailGain, 0f, 3f) || !InRange(DetailCutoffHertz, 1f, 500f))
            throw new ArgumentOutOfRangeException(nameof(ForceFeedbackSettings), "Invalid force feedback settings.");
    }

    private static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}
