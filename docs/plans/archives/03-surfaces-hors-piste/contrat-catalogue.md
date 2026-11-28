# Contrat — catalogue des surfaces, facteur pneu, valeurs initiales

Lu par les prompts 01, 02, 03, 06.

## Catalogue (`src/RacingGame.Physics/Surfaces/`, créé par le prompt 01)

```csharp
/// Propriétés physiques d'un sol hors piste, indépendantes du circuit et du véhicule. Unités SI.
public readonly record struct OffTrackSurfaceSpec(
    // Cisaillement pneu-sol
    float PeakFriction,               // μ de pic (sans dimension)
    float SlidingFrictionFraction,    // part de μ conservée en glisse rapide (0..1)
    float SlidingVelocityScaleMps,    // échelle de la baisse avec la vitesse de glissement (m/s)
    float PeakSlipRatio,              // glissement longitudinal au pic
    float PeakSlipAngleDegrees,       // angle de dérive au pic (°)
    float WetFrictionFactor,          // multiplicateur de μ quand le sol est mouillé (0..1)
    // Enfoncement (Bekker) et résistance du sol
    float LayerDepthMeters,           // épaisseur meuble maximale (m)
    float SinkageExponent,            // n de Bekker
    float CohesiveModulus,            // k_c (N/m^(n+1))
    float FrictionalModulus,          // k_φ (N/m^(n+2))
    float SpeedReliefMps,             // vitesse à laquelle l'enfoncement d'équilibre est divisé par deux
    float SlipSinkageGain,            // enfoncement supplémentaire par unité de glissement
    float SinkTimeConstantSeconds,    // établissement de l'enfoncement
    float BulldozingCoefficient,      // poussée passive du sol devant et à côté de la roue (sans dimension)
    float SoilDensityKgM3,
    float ChassisFriction,            // frottement du fond plat sur ce sol
    // Texture
    float Roughness,                  // 0..1, remplace FlatBvhTrackQuery.Roughness
    float RoughnessLoadAmplitude,     // 0..0.25
    float RoughnessWavelengthMeters);

public sealed class SurfaceCatalog
{
    public static SurfaceCatalog Default { get; }      // chargé depuis surfaces.json, valeurs de repli en code
    public ref readonly OffTrackSurfaceSpec Get(SurfaceType type);  // Tarmac* : spec neutre (aucun enfoncement)
    public static SurfaceCatalog Load(string path);    // valide et lève InvalidDataException si une valeur est hors bornes
}
```

```csharp
/// Vibreur : multiplicateurs du profil d'asphalte du véhicule (sec ou mouillé selon l'échantillon). Rigide, sans enfoncement.
public readonly record struct CurbSurfaceSpec(float DryGripFactor, float WetGripFactor, float SlidingFrictionFraction);

/// Pneus sales : prise sur sol meuble, perte d'adhérence sur l'asphalte, nettoyage en roulant.
public readonly record struct TireContaminationSpec(
    float PickupPerJoule,            // contamination (0..1) gagnée par joule de glissement sur sol meuble
    float PickupPerMeter,            // contamination gagnée par mètre roulé sur sol meuble
    float MaxGripLoss,               // perte de μ sur l'asphalte à contamination 1 (0..1)
    float CleanDistanceMeters,       // distance sur l'asphalte pour passer de 1 à 0,1 sans glisse
    float SlideCleaningGain);        // accélération du nettoyage par la glisse
// SurfaceCatalog expose aussi : ref readonly CurbSurfaceSpec Curb { get; } et ref readonly TireContaminationSpec Contamination { get; }
```

Facteur par pneu (dans `TireModelSettings`, lu depuis `physics.tires.frontModel/rearModel.offTrackGrip`) :

```csharp
/// Multiplicateurs de μ hors piste propres au pneu ; absent = 1 partout. Bornes 0,5..1,5.
public readonly record struct OffTrackGripFactors(float Grass = 1f, float Gravel = 1f, float Sand = 1f, float Dirt = 1f, float Curb = 1f);
```

- Fichier de données : `src/RacingGame.Client/surfaces/surfaces.json`, avec un schéma `surfaces.schema.json` à côté. Le client et le headless lisent le même fichier.
- `VehicleSimulator` reçoit le catalogue par son constructeur (paramètre facultatif, `SurfaceCatalog.Default` par défaut) pour que les scénarios puissent l'injecter.

## Valeurs initiales (estimations à documenter, à affiner par le prompt 06)

| Surface | μ pic | glisse | pic κ / α | humide × | couche (m) | n | k_c (kN/m^(n+1)) | k_φ (kN/m^(n+2)) | relief (m/s) | bulldozing | fond plat μ |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Herbe | 0,50 | 0,60 | 0,12 / 9° | 0,50 | 0,03 | 0,7 | 5 | 1500 | 15 | 0,3 | 0,35 |
| Gravier | 0,60 | 0,90 | 0,25 / 18° | 0,95 | 0,25 | 1,0 | 0 | 900 | 25 | 1,2 | 0,60 |
| Sable | 0,53 | 0,95 | 0,30 / 20° | 1,05 | 0,30 | 1,1 | 1 | 1528 | 18 | 1,5 | 0,55 |
| Terre | 0,70 | 0,75 | 0,15 / 12° | 0,55 | 0,04 | 0,8 | 5 | 1515 | 20 | 0,6 | 0,45 |

Sources : sable sec et limon sableux d'après J. Y. Wong, *Theory of Ground Vehicles* (Land Locomotion Lab) ; μ du sable ≈ tan φ avec φ = 28° ; gravier et herbe estimés.

Autres valeurs initiales (estimations) :
- **Vibreur** : `DryGripFactor` 0,90, `WetGripFactor` 0,70 (appliqué au profil `tarmacWet`), `SlidingFrictionFraction` 0,85.
- **Contamination** : `MaxGripLoss` 0,25, `CleanDistanceMeters` 300, `PickupPerMeter` 0,05 sur l'herbe, la terre et le sable, et la moitié sur le gravier (galets roulés, peu collants).
- **Facteurs de la Porsche (slicks)** : herbe 0,85, terre 0,90, gravier 1,0, sable 1,0, vibreur 1,0.
