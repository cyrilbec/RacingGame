
namespace RacingGame.Physics.Presentation;

/// <summary>
/// Tuning of the keychain pendulum, kept here for the validation of the manifest (twin of RacingGame.Host.Presentation.KeychainPendulumSettings): a small plush hung by a string from the interior mirror (purely visual).
/// </summary>
public sealed record KeychainPendulumSettings
{
    /// <summary>Length of the string from the pivot to the centre of the plush (m), a short string.</summary>
    public float LengthMeters { get; init; } = 0.09f;
    /// <summary>Mass of the plush (kg); it sets how strongly the air drag and the soft contacts act on it.</summary>
    public float MassKg { get; init; } = 0.02f;
    /// <summary>Air drag and friction of the string on the pivot, linear in speed (N·s/m). 0.018 gives about 8 visible swings before the amplitude falls under 10 %.</summary>
    public float DampingNsPerM { get; init; } = 0.018f;
    /// <summary>Restitution of the jerk when the string tightens again (0 = fully inelastic, 1 = elastic); low: a string absorbs most of it.</summary>
    public float StringRestitution { get; init; } = 0.1f;
    /// <summary>Radial speed under which the string tightens without any bounce (m/s).</summary>
    public float StringBounceThresholdMps { get; init; } = 0.15f;
    /// <summary>Period of the twist of the string, the plush turning on itself (s).</summary>
    public float TwistPeriodSeconds { get; init; } = 4.5f;
    /// <summary>Damping ratio of the twist: low, the plush unwinds and winds back several times.</summary>
    public float TwistDampingRatio { get; init; } = 0.04f;
    /// <summary>Twist torque per unit of tangential specific force (rad/s² per m/s²): the centre of mass of the plush is off the axis of the string.</summary>
    public float TwistForceGain { get; init; } = 0.5f;
    /// <summary>Twist torque per rad/s of swing angular velocity (rad/s² per rad/s).</summary>
    public float TwistSwingGain { get; init; } = 0.15f;
    /// <summary>Direction of the offset of the plush's centre of mass around the string at zero twist (rad).</summary>
    public float TwistOffsetPhaseRad { get; init; } = 0.6f;
    /// <summary>Largest twist angle (rad).</summary>
    public float MaxTwistRad { get; init; } = 6.2831855f;
    /// <summary>Stiffness of the soft contacts (N/m): the plush squashes against the windscreen or the mirror.</summary>
    public float ContactStiffnessNPerM { get; init; } = 50f;
    /// <summary>Damping of the soft contacts (N·s/m); about critical for the default mass: no sharp rebound.</summary>
    public float ContactDampingNsPerM { get; init; } = 2f;
    /// <summary>Radius of the plush for the contacts (m).</summary>
    public float ContactRadiusMeters { get; init; } = 0.025f;
    /// <summary>Largest squash of the plush as a share of its radius (visual scale).</summary>
    public float MaxSquash { get; init; } = 0.3f;
    /// <summary>Largest specific-force component considered, per axis (m/s²).</summary>
    public float MaxAccelerationMps2 { get; init; } = 60f;
    /// <summary>Longest internal sub-step (s): the display step is cut so that the result stays stable at any frame rate.</summary>
    public float SubstepSeconds { get; init; } = 0.001f;

    /// <summary>Throws <see cref="InvalidDataException"/> with the name of the first invalid setting.</summary>
    public void Validate()
    {
        Positive(LengthMeters, "length (visual.keychain.lengthMeters)");
        Positive(MassKg, "mass (visual.keychain.massKg)");
        NonNegative(DampingNsPerM, "damping (visual.keychain.dampingNsPerM)");
        if (!float.IsFinite(StringRestitution) || StringRestitution is < 0f or > 1f)
            throw new InvalidDataException("Keychain string restitution (visual.keychain.stringRestitution) must be between 0 and 1.");
        Positive(TwistPeriodSeconds, "twist period (visual.keychain.twistPeriodSeconds)");
        NonNegative(TwistDampingRatio, "twist damping ratio (visual.keychain.twistDampingRatio)");
        NonNegative(ContactStiffnessNPerM, "contact stiffness (visual.keychain.contactStiffnessNPerM)");
        NonNegative(ContactDampingNsPerM, "contact damping (visual.keychain.contactDampingNsPerM)");
        Positive(ContactRadiusMeters, "contact radius");
        Positive(SubstepSeconds, "substep");
    }

    private static void Positive(float value, string name)
    {
        if (!(value > 0f) || !float.IsFinite(value)) throw new InvalidDataException($"Keychain {name} must be positive and finite.");
    }

    private static void NonNegative(float value, string name)
    {
        if (!(value >= 0f) || !float.IsFinite(value)) throw new InvalidDataException($"Keychain {name} must be zero or positive and finite.");
    }
}

