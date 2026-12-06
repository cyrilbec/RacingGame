using System.Numerics;

namespace RacingGame.Host.Presentation;

/// <summary>
/// One blade in the glass frame: direction at angle φ is <c>Rot(Sense·φ)·ZeroDirectionGlass</c>.
/// </summary>
public readonly record struct WindscreenBladeGeometry(Vector2 PivotGlassMeters, Vector2 ZeroDirectionGlass, float Sense,
    float InnerRadiusMeters, float OuterRadiusMeters);

/// <summary>Planar windscreen in the glass frame: rectangle [0 ; W] x [0 ; H], origin bottom left, y up the slope.</summary>
public sealed record WindscreenGlass
{
    public float WidthMeters { get; init; } = 1.4f;
    public float HeightMeters { get; init; } = .8f;
    /// <summary>Inclination above the horizontal (rad), bounded like <see cref="WindscreenWaterSpecs.InclinationRad"/>.</summary>
    public float InclinationRad { get; init; } = .5f;
    /// <summary>Height of the streak left by the parked blades (m).</summary>
    public float ParkLineMeters { get; init; } = .08f;
    /// <summary>At most 4 blades.</summary>
    public WindscreenBladeGeometry[] Blades { get; init; } = [];
}

/// <summary>Tuning of the simulated drops.</summary>
public sealed record WindscreenDropSpecs
{
    public int Capacity { get; init; } = 4096;
    public float SubstepSeconds { get; init; } = 1f / 240f;
    public uint Seed { get; init; } = 0x9E3779B9;
    public float ContactAngleRad { get; init; } = 60f * MathF.PI / 180f;
    public float AdvancingAngleRad { get; init; } = 70f * MathF.PI / 180f;
    public float RecedingAngleRad { get; init; } = 40f * MathF.PI / 180f;
    public float DynamicAdhesionRatio { get; init; } = .6f;
    public float ViscousCoefficient { get; init; } = 60f;
    public float DragCoefficient { get; init; } = 1f;
    public float BoundaryLayerFactor { get; init; } = .5f;
    public float SplashDryA { get; init; } = 5264f;
    public float SplashWetA { get; init; } = 1320f;
    public float SplashDepositFraction { get; init; } = .5f;
    public float MaxContactRadiusMeters { get; init; } = .008f;
    /// <summary>Film thickness left by a sliding drop (m).</summary>
    public float TrailThicknessMeters { get; init; } = 8e-6f;
    // Grille du film : 128 × 64.
    public int FilmCellsX { get; init; } = 128;
    public int FilmCellsY { get; init; } = 64;
    public float BeadUpThicknessMeters { get; init; } = 40e-6f;
    public float DryingSeconds { get; init; } = 90f;
    public float WiperResidualMeters { get; init; } = 2e-6f;
    public float BeadMobilitySeconds { get; init; } = .01f;
}

/// <summary>Water on the windscreen: the sectors the blades sweep, the rest of the glass, the drops' flow.</summary>
public sealed record WindscreenWaterSpecs
{
    /// <summary>Angular sectors over the sweep of each blade. Default 32.</summary>
    public int SectorsPerBlade { get; init; } = 32;
    /// <summary>Coverage gained per mm of rain received. Default 2.5.</summary>
    public float CoveragePerMm { get; init; } = 2.5f;
    /// <summary>Air speed above which the air pushes the drops upward (m/s). Default 25.</summary>
    public float BlowOffSpeedMps { get; init; } = 25f;
    /// <summary>Coverage left on a sector the blade has just crossed. Default 0.05.</summary>
    public float ResidualAfterWipe { get; init; } = .05f;
    /// <summary>Drying time constant without rain (s). Default 90.</summary>
    public float DryingSeconds { get; init; } = 90f;
    /// <summary>Inclination of the glass above the horizontal (rad), bounded to [0.05 ; π/2 − 0.05]; not finite → 0.5. Default 0.5.</summary>
    public float InclinationRad { get; init; } = .5f;
    /// <summary>Acceleration that unpins a large drop (r ≈ 2 mm, m/s²). Default 3.</summary>
    public float PinningMps2 { get; init; } = 3f;
    /// <summary>Terminal speed per m/s² above the pinning (s). Default 0.05.</summary>
    public float MobilitySeconds { get; init; } = .05f;
    /// <summary>Maximum speed of a drop (m/s). Default 2.</summary>
    public float MaxDropSpeedMps { get; init; } = 2f;
}

/// <summary>
/// Tuning of <see cref="KeychainPendulumDynamics"/>: a small plush hung by a string from the interior mirror (purely visual).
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

/// <summary>Half-space the plush must stay in: the points with <c>(p - Point)·Normal ≥ 0</c> (pivot frame, m).</summary>
public readonly record struct KeychainPlane(Vector3 Point, Vector3 Normal);

/// <summary>Axis-aligned box the plush must stay out of (pivot frame, m).</summary>
public readonly record struct KeychainBox(Vector3 Min, Vector3 Max);

/// <summary>Resolved state of one LED. <see cref="Intensity"/> already holds the configured lit or unlit level.</summary>
public struct LedState
{
    public bool Lit;
    public float R, G, B;
    public float Intensity;
}
