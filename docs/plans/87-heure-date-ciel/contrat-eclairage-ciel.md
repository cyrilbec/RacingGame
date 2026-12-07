# Contrat : modèle d'éclairage du ciel (`RacingGame.Frontend/Sky/SkyLightModel.cs`)

Tout est relatif à la **référence** : soleil à 48° d'élévation, même altitude, même trouble. « Actuel » vaut la référence.

```csharp
public readonly record struct SkyLight(float SunDisc, Vector3 SunTransmittanceRel, float SkyIlluminanceRel, float ExposureOffsetEv);
public static class SkyLightModel {
    public const double ReferenceElevationDeg = 48, SolarIlluminanceLux = 128000, PerceptiveK = 0.7, EvFloor = 3, DefaultTurbidity = 0.08;
    public static SkyLight Compute(double sunElevationDeg, double altitudeM, double turbidityBeta = DefaultTurbidity);
    public static SkyLight Reference { get; } // = Compute(48, 0) exactement : (1, (1,1,1), 1, 0)
}
```

## Formules (`e` = élévation apparente en degrés)

1. Disque : `SunDisc = smoothstep(−0.8, 0.8, e)`.
2. Masse d'air (Kasten et Young) : `m(e) = 1 / (sin e + 0.50572·(max(e,0) + 6.07995)^−1.6364)`, `e` borné à `[0, 90]`.
3. Épaisseurs optiques à 680, 550 et 440 nm : Rayleigh `τR = (0.0411, 0.0973, 0.2428)·exp(−altitudeM/8434)` ; aérosols `τA = β·(1.651, 2.175, 2.906)`.
4. Transmittance absolue `T(e) = exp(−(τR + τA)·m(e))` par canal ; `SunTransmittanceRel = T(e) / T(48)` par canal.
5. Ciel diffus horizontal, ciel clair, interpolation linéaire de `log10(lux)` en élévation, bornée aux extrémités :

| e (°) | −18 | −12 | −6 | −3 | 0 | 5 | 10 | 20 | 30 | 48 | 70 | 90 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| lux | 0,0001 | 0,008 | 3,4 | 40 | 500 | 4 000 | 7 000 | 11 000 | 14 000 | 17 000 | 19 000 | 20 000 |

   `SkyIlluminanceRel = Esky(e) / 17000`.
6. Éclairement de la scène : `E = SolarIlluminanceLux · Tvert(e) · max(sin e, 0) · SunDisc + Esky(e)` (`Tvert` = canal 550 nm) ; `SceneEv = log2(E / 2.5)` ; `RefEv = SceneEv(48)` (même altitude et trouble).
7. Exposition perceptive : `TargetEv = clamp(RefEv + PerceptiveK·(SceneEv − RefEv), EvFloor, RefEv)` ; `ExposureOffsetEv = TargetEv − RefEv` (≤ 0).

## Cas de référence (altitude 0, β = 0,08)

| e | SunDisc | SunTransmittanceRel | SkyIlluminanceRel | ExposureOffsetEv |
|---|---|---|---|---|
| 48 | 1 | (1, 1, 1) | 1 | 0 |
| 5 | 1 | (0,2120 ; 0,0880 ; 0,01414) ± 2 % | 0,2353 ± 1 % | −2,904 ± 0,05 |
| 90 | 1 | (1,06 ; 1,10 ; 1,18) ± 2 % | 1,1765 ± 1 % | ∈ [0 ; −0,01] (borné à 0) |
| −20 | 0 | quelconque | < 1e-6 | `EvFloor − RefEv` = −12,02 ± 0,05 |
| 0 | 0,5 | — | 0,02941 ± 1 % | — |

`RefEv` = 15,020 ± 0,01 à l'altitude 0.

## Application par les clients (prompts 07 et 08)

| Champ | Godot | Unreal |
|---|---|---|
| `SunDirection` | base du `DirectionalLight3D` (axe Z = direction convertie) ; uniforme global `rg_sun_direction` pour `SkyShader` | rotation du soleil (repère Unreal = ISO avec Y inversé) |
| `SunDisc` | énergie × `SunDisc` ; lumière gardée visible à énergie nulle | intensité × `SunDisc` |
| `SunTransmittance` | couleur = couleur sèche ⊙ `T/max(T)`, énergie × `max(T)` | couleur de l'inscattering directionnel du brouillard |
| `SkyIlluminanceRel` | énergie de la lumière du brouillard | luminance d'inscattering du brouillard |
| `ExposureOffsetEv` | exposition × `2^(−offset)` ; plage de l'exposition auto décalée d'autant | exposition auto min = 15,0 + offset − 0,5, max = 15,0 + offset + 0,5 |

Ces facteurs se multiplient avec ceux de la météo (`WeatherLookView`), jamais ne les remplacent. Mode 0 (Actuel) : aucun de ces chemins n'est pris.
