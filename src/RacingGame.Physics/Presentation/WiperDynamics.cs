using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// Passive motion of a parked windscreen wiper. All quantities are SI; angles are radians.
/// The arm is a spring-loaded, gear-driven lever: it cannot sweep freely, but it yaws a few degrees on its
/// gear backlash. It would lift off the glass only if the air and the body accelerations overcame the spring preload.
/// </summary>
public sealed record WiperSettings
{
    /// <summary>Air density (kg/m³).</summary>
    public float AirDensityKgPerM3 { get; init; } = 1.225f;
    /// <summary>Effective arm length, from the pivot to the equivalent centre of percussion of the arm and blade (m).</summary>
    public float EffectiveLengthMeters { get; init; } = 0.6f;
    /// <summary>Natural frequency of the yaw backlash (Hz).</summary>
    public float YawFrequencyHz { get; init; } = 3.5f;
    /// <summary>Damping ratio of the yaw backlash.</summary>
    public float YawDamping { get; init; } = 0.3f;
    /// <summary>Yaw stop either side of the park position (rad); the gear train does not let the arm go further.</summary>
    public float YawLimitRad { get; init; } = 0.17f;
    /// <summary>Weathervane torque per unit dynamic pressure, in rad/s² per Pa: aligns the arm with the air flowing along the glass.</summary>
    public float WindAlignmentGain { get; init; } = 0.0125f;
    /// <summary>Natural frequency of the arm spring when lifted (Hz).</summary>
    public float LiftFrequencyHz { get; init; } = 5f;
    /// <summary>Damping ratio of the lift hinge.</summary>
    public float LiftDamping { get; init; } = 0.2f;
    /// <summary>Spring preload pressing the arm on the glass, as an angular acceleration (rad/s²), gravity excluded (the accelerometer reading already carries it).</summary>
    public float SpringPreloadRadPerSec2 { get; init; } = 220f;
    /// <summary>
    /// Aerodynamic lift per unit dynamic pressure, in rad/s² per Pa (the blade carries a deflector). With the defaults the lift,
    /// the worst normal inertia (<see cref="MaxSpecificForceMps2"/>) and the buffeting together stay under the spring preload
    /// up to 340 km/h: the arm never leaves the glass, its contact only gets lighter.
    /// </summary>
    public float LiftGain { get; init; } = 0.015f;
    /// <summary>Peak buffeting excitation at 3000 Pa (about 250 km/h), in rad/s²; scales with the dynamic pressure.</summary>
    public float BuffetAtReferencePressure { get; init; } = 2f;
    /// <summary>Largest specific force considered, per axis (m/s²); protects the model from sampling spikes.</summary>
    public float MaxSpecificForceMps2 { get; init; } = 60f;
}

/// <summary>
/// Glass frame: +X to the right of the vehicle, +Y normal to the windscreen (outwards), +Z along the parked arm
/// (up the glass), so that the air of a car moving forward flows along +Z.
/// </summary>
public sealed class WiperDynamics(WiperSettings? settings = null)
{
    private const float ReferencePressurePa = 3000f;
    private const float MaxSubstepSeconds = 1f / 240f;

    private readonly WiperSettings _settings = settings ?? new WiperSettings();
    private float _yawRate;
    private float _liftRate;
    private float _time;

    /// <summary>Yaw about the glass normal, positive toward +X (rad).</summary>
    public float YawRad { get; private set; }
    /// <summary>Lift of the arm off the glass, never negative (rad).</summary>
    public float LiftRad { get; private set; }
    /// <summary>
    /// Part of the spring preload that still presses the blade on the glass, in [0, 1]: the preload minus the net lifting
    /// action (aerodynamic lift, normal inertia, buffeting), floored at zero; zero while the blade is off the glass. The one
    /// contact-pressure law, shared with the friction of <see cref="WiperSystem"/>.
    /// </summary>
    public float ContactLoadFraction { get; private set; } = 1f;

    public void Reset()
    {
        YawRad = LiftRad = _yawRate = _liftRate = _time = 0f;
        ContactLoadFraction = 1f;
    }

    /// <param name="deltaSeconds">Elapsed time.</param>
    /// <param name="airVelocityMps">Air velocity relative to the vehicle, in the glass frame.</param>
    /// <param name="specificForceMps2">Body acceleration minus gravity (what an accelerometer reads), in the glass frame.</param>
    public void Step(float deltaSeconds, Vector3 airVelocityMps, Vector3 specificForceMps2)
    {
        if (!(deltaSeconds > 0f) || !float.IsFinite(deltaSeconds)) return;
        if (!IsFinite(airVelocityMps) || !IsFinite(specificForceMps2)) { Reset(); return; }

        float limit = _settings.MaxSpecificForceMps2;
        Vector3 force = Vector3.Clamp(specificForceMps2, new Vector3(-limit), new Vector3(limit));
        float pressure = 0.5f * _settings.AirDensityKgPerM3 * airVelocityMps.LengthSquared();
        // Direction of the flow along the glass, from the arm axis toward +X.
        float flowAngle = airVelocityMps.X * airVelocityMps.X + airVelocityMps.Z * airVelocityMps.Z > 1e-2f
            ? MathF.Atan2(airVelocityMps.X, airVelocityMps.Z) : 0f;

        int steps = Math.Max(1, (int)MathF.Ceiling(deltaSeconds / MaxSubstepSeconds));
        float dt = deltaSeconds / steps;
        for (int i = 0; i < steps; i++)
            Substep(dt, pressure, flowAngle, force);
    }

    private void Substep(float dt, float pressure, float flowAngle, Vector3 force)
    {
        WiperSettings s = _settings;
        _time += dt;
        float scale = pressure / ReferencePressurePa;
        float buffet = s.BuffetAtReferencePressure * scale *
            (MathF.Sin(MathF.Tau * 4.3f * _time) + 0.6f * MathF.Sin(MathF.Tau * 6.1f * _time + 1.3f) +
             0.4f * MathF.Sin(MathF.Tau * 7.7f * _time + 2.1f));
        float buffetYaw = s.BuffetAtReferencePressure * scale *
            (MathF.Sin(MathF.Tau * 2.7f * _time + 0.7f) + 0.5f * MathF.Sin(MathF.Tau * 3.9f * _time + 2.9f));

        // Yaw: backlash spring, weathervane torque toward the flow, inertial torque of the lateral force.
        float yawOmega = MathF.Tau * s.YawFrequencyHz;
        float yawAcceleration =
            -yawOmega * yawOmega * YawRad - 2f * s.YawDamping * yawOmega * _yawRate +
            s.WindAlignmentGain * pressure * MathF.Sin(2f * (flowAngle - YawRad)) -
            force.X / s.EffectiveLengthMeters + buffetYaw;
        _yawRate += yawAcceleration * dt;
        YawRad += _yawRate * dt;
        if (MathF.Abs(YawRad) > s.YawLimitRad)
        {
            YawRad = MathF.CopySign(s.YawLimitRad, YawRad);
            if (_yawRate * YawRad > 0f) _yawRate *= -0.2f;
        }

        // Lift: aerodynamic lift and the inertia of a body accelerating along the glass normal fight the spring.
        float liftOmega = MathF.Tau * s.LiftFrequencyHz;
        float airLift = s.LiftGain * pressure;
        float liftAcceleration =
            airLift - s.SpringPreloadRadPerSec2 - liftOmega * liftOmega * LiftRad -
            2f * s.LiftDamping * liftOmega * _liftRate - force.Y / s.EffectiveLengthMeters + buffet;
        float lifting = airLift - force.Y / s.EffectiveLengthMeters + buffet;
        ContactLoadFraction = LiftRad > 0f ? 0f : Math.Clamp(1f - lifting / s.SpringPreloadRadPerSec2, 0f, 1f);
        // The arm rests on the glass: it only leaves it when the net torque is positive.
        if (LiftRad <= 0f && liftAcceleration < 0f && _liftRate <= 0f)
        {
            LiftRad = 0f;
            _liftRate = 0f;
            return;
        }
        _liftRate += liftAcceleration * dt;
        LiftRad += _liftRate * dt;
        if (LiftRad < 0f)
        {
            LiftRad = 0f;
            _liftRate = MathF.Max(0f, -_liftRate * 0.2f);
        }
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
