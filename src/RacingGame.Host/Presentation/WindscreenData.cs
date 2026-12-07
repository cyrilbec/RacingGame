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

/// <summary>Resolved state of one LED. <see cref="Intensity"/> already holds the configured lit or unlit level.</summary>
public struct LedState
{
    public bool Lit;
    public float R, G, B;
    public float Intensity;
}
