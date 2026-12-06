using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>Tuning of <see cref="WindowNetDynamics"/>: a window net stretched across the door opening.</summary>
public sealed record WindowNetSettings
{
    /// <summary>Natural frequency of the billow across the opening (Hz): the net is tensioned between the roll cage and the door.</summary>
    public float LateralFrequencyHz { get; init; } = 4.0f;
    /// <summary>Natural frequency of the swing along the car (Hz).</summary>
    public float LongitudinalFrequencyHz { get; init; } = 5.0f;
    /// <summary>Natural frequency of the sag and bounce (Hz).</summary>
    public float VerticalFrequencyHz { get; init; } = 6.0f;
    /// <summary>Damping ratio: a tensioned textile net is lightly damped and quivers briefly after a corner.</summary>
    public float Damping { get; init; } = 0.25f;
    /// <summary>Share of the free displacement (acceleration / ω²) that is reached, the straps and the frame holding the rest.</summary>
    public float Compliance { get; init; } = 0.3f;
    /// <summary>Largest displacement of the centre of the net per axis (m).</summary>
    public float MaxOffsetMeters { get; init; } = 0.02f;
    /// <summary>Frequency of the ripple that runs along the net (Hz), excited by bumps and jerks.</summary>
    public float RippleFrequencyHz { get; init; } = 12f;
    /// <summary>Damping ratio of the ripple.</summary>
    public float RippleDamping { get; init; } = 0.10f;
    /// <summary>Ripple amplitude per m/s³ of jerk (m per m/s³).</summary>
    public float RippleGain { get; init; } = 0.00004f;
    /// <summary>Largest ripple amplitude (m).</summary>
    public float MaxRippleMeters { get; init; } = 0.006f;
    /// <summary>Largest specific-force deviation considered, per axis (m/s²).</summary>
    public float MaxAccelerationMps2 { get; init; } = 50f;
}

/// <summary>
/// Passive motion of a window net from the vehicle's accelerations. Axes are those of the vehicle model: +X right, +Y up,
/// +Z backwards. The net's edges are fixed to the frame; <see cref="CenterOffsetMeters"/> is how far its middle has moved,
/// and <see cref="Ripple"/> the amplitude of a travelling wave (m) excited by bumps and by changes of acceleration.
/// </summary>
public sealed class WindowNetDynamics(WindowNetSettings? settings = null) : IWindowNetDynamics
{
    private const float MaxSubstepSeconds = 1f / 240f;

    private readonly WindowNetSettings _settings = settings ?? new WindowNetSettings();
    private Vector3 _velocity;
    private float _rippleVelocity;
    private Vector3 _previousDynamic;
    private bool _hasPrevious;

    /// <summary>Displacement of the middle of the net from its rest position, in the vehicle model axes (m).</summary>
    public Vector3 CenterOffsetMeters { get; private set; }
    /// <summary>Signed amplitude of the ripple (m); the sign alternates as the wave oscillates.</summary>
    public float Ripple { get; private set; }

    public void Reset()
    {
        CenterOffsetMeters = Vector3.Zero;
        _velocity = Vector3.Zero;
        Ripple = 0f;
        _rippleVelocity = 0f;
        _previousDynamic = Vector3.Zero;
        _hasPrevious = false;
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

        WindowNetSettings s = _settings;
        float limit = s.MaxAccelerationMps2;
        Vector3 dynamic = Vector3.Clamp(
            specificForceMps2 - new Vector3(0f, DriverBodyDynamics.Gravity, 0f), new Vector3(-limit), new Vector3(limit));
        // The net lags the car: a force to the right moves it to the left, relative to the cabin.
        Vector3 drive = -dynamic * s.Compliance;
        Vector3 omega = new(
            MathF.Tau * s.LateralFrequencyHz, MathF.Tau * s.VerticalFrequencyHz, MathF.Tau * s.LongitudinalFrequencyHz);

        // The ripple is excited by the rate of change of the force (bumps, kerbs, gear shocks), not by its steady level.
        Vector3 jerk = _hasPrevious ? (dynamic - _previousDynamic) / deltaSeconds : Vector3.Zero;
        _previousDynamic = dynamic;
        _hasPrevious = true;
        float excitation = Math.Clamp(jerk.Y * 0.6f + jerk.X * 0.3f, -600f, 600f) * s.RippleGain;
        float rippleOmega = MathF.Tau * s.RippleFrequencyHz;

        int steps = Math.Max(1, (int)MathF.Ceiling(deltaSeconds / MaxSubstepSeconds));
        float dt = deltaSeconds / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector3 acceleration = drive - omega * omega * CenterOffsetMeters - 2f * s.Damping * omega * _velocity;
            _velocity += acceleration * dt;
            CenterOffsetMeters += _velocity * dt;
            Vector3 clamped = Vector3.Clamp(CenterOffsetMeters, new Vector3(-s.MaxOffsetMeters), new Vector3(s.MaxOffsetMeters));
            if (clamped != CenterOffsetMeters)
            {
                // The net is taut: the speed into the stop is lost.
                if (clamped.X != CenterOffsetMeters.X) _velocity.X = 0f;
                if (clamped.Y != CenterOffsetMeters.Y) _velocity.Y = 0f;
                if (clamped.Z != CenterOffsetMeters.Z) _velocity.Z = 0f;
                CenterOffsetMeters = clamped;
            }

            float rippleAcceleration = rippleOmega * rippleOmega * excitation
                - rippleOmega * rippleOmega * Ripple - 2f * s.RippleDamping * rippleOmega * _rippleVelocity;
            _rippleVelocity += rippleAcceleration * dt;
            Ripple = Math.Clamp(Ripple + _rippleVelocity * dt, -s.MaxRippleMeters, s.MaxRippleMeters);
        }
    }
}
