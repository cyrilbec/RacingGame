using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>Tuning of <see cref="DriverBodyDynamics"/>: the driver's head and torso held by a racing harness.</summary>
public sealed record DriverBodySettings
{
    /// <summary>Natural frequency of the head laterally (Hz): the torso leans against the harness and the seat.</summary>
    public float LateralFrequencyHz { get; init; } = 2.0f;
    /// <summary>Natural frequency of the head longitudinally (Hz): the harness holds the torso in braking.</summary>
    public float LongitudinalFrequencyHz { get; init; } = 2.5f;
    /// <summary>Natural frequency of the head vertically (Hz): seat cushion and spine.</summary>
    public float VerticalFrequencyHz { get; init; } = 3.5f;
    /// <summary>Damping ratio of the three axes.</summary>
    public float Damping { get; init; } = 0.45f;
    /// <summary>Share of the free displacement (acceleration / ω²) that remains once the muscles and the harness have acted.</summary>
    public float Compliance { get; init; } = 0.6f;
    /// <summary>Largest head displacement per axis (m).</summary>
    public float MaxOffsetMeters { get; init; } = 0.12f;
    /// <summary>Head pitch per metre of longitudinal displacement (rad/m): the head dips in braking.</summary>
    public float PitchPerMeter { get; init; } = 1.2f;
    /// <summary>Head roll per metre of lateral displacement (rad/m): the head leans into the corner.</summary>
    public float RollPerMeter { get; init; } = 1.0f;
    /// <summary>Largest specific-force deviation considered, per axis (m/s²).</summary>
    public float MaxAccelerationMps2 { get; init; } = 50f;
    /// <summary>Share of the head displacement followed by the torso, which the shoulder straps follow.</summary>
    public float TorsoShare { get; init; } = 0.6f;
}

/// <summary>
/// Passive motion of the driver's head from the vehicle's accelerations. Axes are those of the vehicle model:
/// +X to the right, +Y up, +Z backwards. The input is the specific force (acceleration minus gravity), whose
/// level-ground rest value (0, g, 0) is subtracted so that only the dynamic part moves the head.
/// </summary>
public sealed class DriverBodyDynamics(DriverBodySettings? settings = null) : IDriverBodyDynamics
{
    public const float Gravity = 9.80665f;
    private const float MaxSubstepSeconds = 1f / 240f;

    private readonly DriverBodySettings _settings = settings ?? new DriverBodySettings();
    private Vector3 _velocity;

    /// <summary>Displacement of the head from its rest position, in the vehicle model axes (m).</summary>
    public Vector3 HeadOffsetMeters { get; private set; }
    /// <summary>Head rotation: X pitch (positive looks down), Z roll (positive leans to the left, counter-clockwise for the driver), in radians.</summary>
    public Vector3 HeadAnglesRad => new(
        _settings.PitchPerMeter * -HeadOffsetMeters.Z, 0f, _settings.RollPerMeter * HeadOffsetMeters.X);
    /// <summary>Displacement of the torso, followed by the harness (m).</summary>
    public Vector3 TorsoOffsetMeters => HeadOffsetMeters * _settings.TorsoShare;

    public void Reset()
    {
        HeadOffsetMeters = Vector3.Zero;
        _velocity = Vector3.Zero;
    }

    /// <param name="specificForceMps2">Specific force in the vehicle model axes (what an accelerometer reads).</param>
    public void Step(float deltaSeconds, Vector3 specificForceMps2)
    {
        if (!(deltaSeconds > 0f) || !float.IsFinite(deltaSeconds)) return;
        if (!float.IsFinite(specificForceMps2.X) || !float.IsFinite(specificForceMps2.Y) || !float.IsFinite(specificForceMps2.Z))
        {
            Reset();
            return;
        }

        DriverBodySettings s = _settings;
        float limit = s.MaxAccelerationMps2;
        Vector3 dynamic = Vector3.Clamp(specificForceMps2 - new Vector3(0f, Gravity, 0f), new Vector3(-limit), new Vector3(limit));
        // The head lags the car: a force to the right moves it to the left, relative to the cabin.
        Vector3 drive = -dynamic * s.Compliance;
        Vector3 omega = new(
            MathF.Tau * s.LateralFrequencyHz, MathF.Tau * s.VerticalFrequencyHz, MathF.Tau * s.LongitudinalFrequencyHz);

        int steps = Math.Max(1, (int)MathF.Ceiling(deltaSeconds / MaxSubstepSeconds));
        float dt = deltaSeconds / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector3 acceleration = drive - omega * omega * HeadOffsetMeters - 2f * s.Damping * omega * _velocity;
            _velocity += acceleration * dt;
            HeadOffsetMeters += _velocity * dt;
            Vector3 clamped = Vector3.Clamp(HeadOffsetMeters, new Vector3(-s.MaxOffsetMeters), new Vector3(s.MaxOffsetMeters));
            if (clamped != HeadOffsetMeters)
            {
                // Against the harness or the head restraint: the speed into the stop is lost.
                if (clamped.X != HeadOffsetMeters.X) _velocity.X = 0f;
                if (clamped.Y != HeadOffsetMeters.Y) _velocity.Y = 0f;
                if (clamped.Z != HeadOffsetMeters.Z) _velocity.Z = 0f;
                HeadOffsetMeters = clamped;
            }
        }
    }
}
