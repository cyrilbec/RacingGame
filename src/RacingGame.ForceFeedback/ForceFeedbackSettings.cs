namespace RacingGame.ForceFeedback;

/// <summary>
/// Force feedback processing for a direct drive base. Torques are physical N·m at the steering wheel.
/// </summary>
/// <param name="ReferenceTorqueNm">Maximum torque of the base, corresponding to a normalized command of one (12 for a Moza R12 V2).</param>
/// <param name="OutputLimit">Safety ceiling as a fraction of the reference torque, between zero and one. Not a compressor: a hard clamp.</param>
/// <param name="NominalGain">Steering weight: linear multiplier of the mixed physical torque at 100 percent global force.</param>
/// <param name="Sign">Output direction, either +1 or -1.</param>
/// <param name="FilterHertz">Optional cutoff of the low band only, or zero (default) for no filtering.</param>
/// <param name="MaxSampleAgeSeconds">Maximum time a live sample may drive the actuator.</param>
/// <param name="GainRampSeconds">Time required to slew through the full global gain range.</param>
/// <param name="SoftLockRampRadians">
/// Wheel rotation past the vehicle lock over which the soft-lock torque rises to the ceiling, or zero to disable it.
/// </param>
/// <param name="LowBandGain">Gain of the low band (alignment, front saturation, rear breakaway).</param>
/// <param name="HighBandGain">Gain of the high band (road relief, curbs, slip vibration).</param>
/// <param name="AlignmentGain">Gain of the aligning torque inside the low band.</param>
/// <param name="FrontSaturationGain">Strength of the early lightening that announces understeer (0 = off, 1 = full removal of the aligning torque at the limit).</param>
/// <param name="RearSlipGain">Gain of the counter-steer pull when the rear steps out.</param>
/// <param name="LongitudinalSlipGain">Gain of the lock-up and wheel spin vibration.</param>
/// <param name="AbsGain">Gain of the ABS modulator pulses (0 to 5, default 1). Added at the steering wheel after the nominal gain, independent of the high band gain.</param>
/// <param name="RoadGain">Gain of the road relief and curb vibration.</param>
/// <param name="DampingLowSpeedNmsPerRad">Simulated damping at standstill and low speed, in N·m per rad/s of wheel speed.</param>
/// <param name="DampingHighSpeedNmsPerRad">Simulated damping at high speed, in N·m per rad/s.</param>
/// <param name="DampingBlendSpeedMps">Speed at which the damping is halfway between its low and high speed values.</param>
/// <param name="RearSlipDampingRelease">Fraction of the damping removed when the rear breaks away, so the wheel spins freely to counter-steer.</param>
/// <param name="InertiaKgM2">Virtual inertia of the wheel, in kg·m², for a natural, non-oscillating return to center.</param>
/// <param name="FrictionNm">Coulomb friction of the wheel, in N·m. Zero by default.</param>
/// <param name="AngularVelocityFilterHertz">Cutoff of the filter on the wheel speed used by the simulated effects.</param>
/// <param name="LowBandLeadSeconds">Lead of the low band, in seconds: the torque is extended by this time times its smoothed derivative,
/// which cancels the lag of the tire and chassis response and keeps the released wheel from oscillating. Zero disables it.</param>
/// <param name="DirectDriveRevision">Version of the settings model. Profiles saved before it (belt-drive era: filter, 80 N·m reference) are reset to the direct drive defaults when loaded.</param>
/// <param name="SoftLockDampingNmsPerRad">Damping added beyond the vehicle lock, in N·m per rad/s, against rebound at the stop.</param>
/// <param name="SteeringSystemGain">Gain of the steering mechanics of the vehicle (<c>physics.steering.system</c>: inertia, friction, damping), linear, 1 by default.</param>
public sealed record ForceFeedbackSettings(
    float ReferenceTorqueNm = 12f, float OutputLimit = 1f, float NominalGain = 0.19f, int Sign = 1,
    float FilterHertz = 0f, float MaxSampleAgeSeconds = 0.035f, float GainRampSeconds = 0.14f,
    float SoftLockRampRadians = 0.06f,
    float LowBandGain = 1f, float HighBandGain = 1f,
    float AlignmentGain = 1f, float FrontSaturationGain = 0.6f, float RearSlipGain = 1f,
    float LongitudinalSlipGain = 1f, float RoadGain = 1f,
    float DampingLowSpeedNmsPerRad = 0.8f, float DampingHighSpeedNmsPerRad = 0.15f, float DampingBlendSpeedMps = 20f,
    float RearSlipDampingRelease = 0.85f, float InertiaKgM2 = 0.005f, float FrictionNm = 0f,
    float AngularVelocityFilterHertz = 40f, float SoftLockDampingNmsPerRad = 2f, float LowBandLeadSeconds = 0.05f,
    int DirectDriveRevision = 1, float AbsGain = 1f, float SteeringSystemGain = 1f)
{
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
            || Sign is not (1 or -1) || !float.IsFinite(FilterHertz) || FilterHertz is < 0f or > 1000f
            || !float.IsFinite(MaxSampleAgeSeconds) || MaxSampleAgeSeconds is < 0.005f or > 0.1f
            || !float.IsFinite(GainRampSeconds) || GainRampSeconds is < 0f or > 5f
            || !float.IsFinite(SoftLockRampRadians) || SoftLockRampRadians is < 0f or > 1f
            || !InRange(LowBandGain, 0f, 5f) || !InRange(HighBandGain, 0f, 5f)
            || !InRange(AlignmentGain, 0f, 5f) || !InRange(FrontSaturationGain, 0f, 2f) || !InRange(RearSlipGain, 0f, 5f)
            || !InRange(LongitudinalSlipGain, 0f, 5f) || !InRange(AbsGain, 0f, 5f) || !InRange(RoadGain, 0f, 5f)
            || !InRange(DampingLowSpeedNmsPerRad, 0f, 20f) || !InRange(DampingHighSpeedNmsPerRad, 0f, 20f)
            || !InRange(DampingBlendSpeedMps, 1f, 200f) || !InRange(RearSlipDampingRelease, 0f, 1f)
            || !InRange(InertiaKgM2, 0f, 1f) || !InRange(FrictionNm, 0f, 5f)
            || !InRange(AngularVelocityFilterHertz, 5f, 500f) || !InRange(LowBandLeadSeconds, 0f, 0.2f) || !InRange(SoftLockDampingNmsPerRad, 0f, 20f)
            || !InRange(SteeringSystemGain, 0f, 2f))
            throw new ArgumentOutOfRangeException(nameof(ForceFeedbackSettings), "Invalid force feedback settings.");
    }

    private static bool InRange(float value, float min, float max) => float.IsFinite(value) && value >= min && value <= max;
}
