# Contrat — eau sur la piste

Lu par les prompts 02, 03, 04, 07, 11. Un prompt peut ajouter des membres, pas renommer ni changer ceux-ci. Les constantes sont des valeurs initiales.

## Carte de drainage (`src/RacingGame.Physics/Track/TrackDrainageMap.cs`, prompt 02)

```csharp
public sealed class TrackDrainageMap
{
    public const float StationCellMeters = 0.5f, LateralCellMeters = 0.25f;
    public RoadGridLayout Layout { get; }                 // géométrie du plan 02
    public ReadOnlySpan<float> CapacityMeters { get; }   // profondeur de cuvette (surface remplie − terrain), 0 à 0,05 m
    public ReadOnlySpan<float> SlopeStation { get; }     // pente de la surface remplie, dz/ds
    public ReadOnlySpan<float> SlopeLateral { get; }     // dz/dd, d positif à gauche
    public ReadOnlySpan<byte> Material { get; }          // SurfaceMaterialId sous le centre de la cellule
    public static TrackDrainageMap Uniform(RoadGridLayout layout, float crossSlope = 0.02f); // repli : dévers depuis l'axe, sans cuvette
    public static TrackDrainageMap Read(Stream stream);  // "RWB1", version u16 = 1, Brotli ; InvalidDataException
    public void Write(Stream stream);
    public byte[] ContentHash();
}
```

Surface remplie : remplissage des cuvettes par inondation prioritaire (priority-flood, epsilon 1e-5 m par cellule vers l'exutoire) sur la hauteur du terrain au centre de chaque cellule. Fichier `water.bin` du circuit, bloc `"water": { "map": "water.bin", "halfWidthMeters": 12 }` de `stage.json` ; absent = `Uniform`.

## État (`src/RacingGame.Physics/Track/TrackWaterState.cs`, prompt 03)

```csharp
public enum InitialTrackWater : byte { Dry, Damp, Wet, Soaked, FromWeather }

public sealed record TrackWaterSettings
{
    public float WetnessReferenceMeters { get; init; } = 0.00015f;  // H0
    public float ManningN { get; init; } = 0.015f;                  // asphalte
    public float EvaporationMmPerHourAt20C { get; init; } = 0.6f;
    public float WheelClearFraction { get; init; } = 0.6f;          // à 30 m/s et plus, proportionnel en dessous
    public float WheelLateralShare { get; init; } = 0.3f;           // part de l'eau chassée reportée sur les cellules voisines
    public float OffRoadHoldMeters { get; init; } = 0.002f;         // hauteur d'eau maximale hors bande
    public float SliceSeconds { get; init; } = 0.25f;               // toute la grille mise à jour par tranches sur cette période
    public float PublishIntervalSeconds { get; init; } = 0.25f;
}

public sealed class TrackWaterState
{
    public TrackWaterState(RoadAlignment road, TrackDrainageMap drainage, TrackWaterSettings settings, WeatherTimeline weather);
    public void Reset(InitialTrackWater initial);                    // films 0 / 0,05 / 0,5 / 1,5 mm ; cuvettes vides / vides / à moitié / pleines ; FromWeather = équilibre de la 1re clé
    public void Step(double simulatedSeconds, float dt);             // une tranche : pluie, ruissellement, évaporation
    public float DepthMeters(float station, float offset);           // bilinéaire ; hors bande : OffRoadDepthMeters
    public float OffRoadDepthMeters { get; }
    public static float Wetness(float depthMeters, float referenceMeters); // 1 − exp(−h / H0)
    /// Seul chemin d'écriture des roues. Retourne la masse chassée (kg/s).
    public float ApplyWheelPass(float station, float offset, float widthMeters, float speedMps, float dt);
    public WaterSnapshot? Latest { get; }
    public void PublishIfDue(double simulatedSeconds);
    public byte[] ContentHash();
}

/// R8 par cellule : 255 · √(h / 5 mm), borné. Version croissante.
public sealed record WaterSnapshot(int Version, RoadGridLayout Layout, byte[] R8, float Intensity, float CloudCover01, float OffRoadDepthMeters);
```

## Équations (temps météo `dtw = dt · TimeScale` sauf pour les roues)

- Pluie : `h += r · dtw`, `r` = mm/h / 3,6e6.
- Ruissellement (Manning, nappe) : `h_f = max(0, h − capacité)`, débit par mètre `q = h_f^(5/3) · √S / n` le long de la pente de la surface remplie, schéma amont vers les cellules aval ; pas limité par CFL (sous-pas si `q/h_f · dtw > 0,5 · cellule`). Masse conservée.
- Évaporation : `e = E20 · (1 + 1,5 · (1 − nuages)) · 2^((T − 20)/10)` mm/h, `h = max(0, h − e · dtw)`.
- Roue : sur les cellules sous la largeur, `Δh = −h · WheelClearFraction · min(1, v / 30) · (v · dt / StationCellMeters)` borné à `h` ; `WheelLateralShare` de Δh reporté sur les cellules latérales voisines ; le reste est chassé (gerbe).
- Hors bande : `OffRoadDepth` suit pluie − évaporation − infiltration, borné à `OffRoadHoldMeters`.
- Humidité d'un échantillon : `w = Wetness(h, H0)`.
