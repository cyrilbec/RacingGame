using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>
/// One blade in the glass frame (contract api): direction at angle φ is <c>Rot(Sense·φ)·ZeroDirectionGlass</c>.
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

/// <summary>Tuning of the simulated drops. Defaults from the plan contracts (Capacity = prompt 01 result).</summary>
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
    /// <summary>Film thickness left by a sliding drop (m); 8e-6 since 2026-11-29 (filet, contract film).</summary>
    public float TrailThicknessMeters { get; init; } = 8e-6f;
    // Grille du film : 128 × 64 depuis la décision « grille du film plus grossière » (2026-11-29, contrat-film).
    public int FilmCellsX { get; init; } = 128;
    public int FilmCellsY { get; init; } = 64;
    public float BeadUpThicknessMeters { get; init; } = 40e-6f;
    public float DryingSeconds { get; init; } = 90f;
    public float WiperResidualMeters { get; init; } = 2e-6f;
    public float BeadMobilitySeconds { get; init; } = .01f;
}
