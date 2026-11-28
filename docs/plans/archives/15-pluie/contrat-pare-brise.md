# Contrat — pare-brise mouillé

Lu par les prompts 08, 09, 10. Un prompt peut ajouter, pas renommer. Les constantes sont des valeurs initiales.

## Modèle (`src/RacingGame.Physics/Presentation/WindscreenWater.cs`, prompt 08)

Calcul de présentation pur, sans Godot, sans allocation par pas.

```csharp
namespace RacingGame.Physics.Presentation;

public sealed record WindscreenWaterSpecs
{
    public int SectorsPerBlade { get; init; } = 32;            // secteurs angulaires sur la course de chaque balai
    public float CoveragePerMm { get; init; } = 2.5f;          // couverture gagnée par mm de pluie reçue
    public float BlowOffSpeedMps { get; init; } = 25f;         // au-delà, l'air pousse les gouttes vers le haut
    public float ResidualAfterWipe { get; init; } = 0.05f;
    public float DryingSeconds { get; init; } = 90f;           // constante de séchage sans pluie
}

public sealed class WindscreenWater
{
    public WindscreenWater(WindscreenWaterSpecs specs, int bladeCount);
    public void Reset();
    /// bladeAnglesRad : angle affiché de chaque balai ; sweepMinRad/sweepMaxRad : course ; sprayKgPerM2PerS : gerbe reçue (0 aujourd'hui).
    public void Step(float dt, float rainRateMmPerH, in Vector3 airVelocityBodyMps,
        ReadOnlySpan<float> bladeAnglesRad, float sweepMinRad, float sweepMaxRad, float sprayKgPerM2PerS);
    public ReadOnlySpan<float> Coverage(int blade);            // 0..1 par secteur
    public float UnsweptCoverage { get; }                      // hors zone balayée
    public float WetnessUnderBlade(int blade);                 // 0 sec .. 1 mouillé, pour le frottement
    public Vector2 FlowDirectionGlass { get; }                 // sens d'écoulement des gouttes dans le repère vitre
}
```

- Pluie reçue : `rainRate · (1 + |vₓ| / 15)` (la vitesse ramasse les gouttes sur une vitre inclinée).
- Un balai qui passe sur un secteur le ramène à `ResidualAfterWipe` et ajoute un film qui sèche en `DryingSeconds`.

## Frottement des balais (`WiperFrictionSpecs`, prompt 08)

- Nouveaux champs : `WetStaticFriction` = 0,25, `WetDynamicFriction` = 0,15.
- `μ = lerp(μ_sec, μ_mouillé, WetnessUnderBlade)` ; `WiperSystem.Step` reçoit l'humidité par balai, défaut 0 = comportement actuel au bit près.
- Sur vitre mouillée, la vitesse de broutement n'est plus atteinte : pas de crissement ; sur vitre sèche, comportement actuel.
