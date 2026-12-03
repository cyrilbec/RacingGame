# Contrat — panache de gerbe (`SprayPlume`)

Fichier : `src/RacingGame.Host/Presentation/SprayPlume.cs` (namespace `RacingGame.Host.Presentation`, types `internal`). Repère ISO 8855 (+X avant, +Y gauche, +Z haut), unités SI. Aucune allocation après le constructeur ; aucune lecture de `RacingGame.Physics` hors types de données.

## Types

```
internal readonly record struct SprayPlumeSettings   // valeurs par défaut = constantes Default* ci-dessous
internal readonly record struct SprayCarInput(Vector3 PositionMeters, Quaternion Orientation, Vector3 VelocityMps,
    Vector3 RearEmitterBodyMeters, Vector4 SprayKgPerS, Vector4 WaterDepthMeters);   // roues AVG, AVD, ARG, ARD
internal readonly record struct SprayRates(float BowKgPerS, float JetKgPerS, float MistKgPerS);
internal readonly record struct SprayPuff(Vector3 CenterMeters, Vector3 VelocityMps, float RadiusMeters,
    float MassKg, float OpticalDepth, float AgeSeconds);
internal sealed class SprayPlume
    const int MaxCars = 32, PuffsPerCar = 64
    SprayPlume(SprayPlumeSettings settings)
    static SprayRates Split(float sprayKgPerS, float waterDepthMeters, float speedMps, in SprayPlumeSettings s)
    void Reset()
    void Step(float dt, ReadOnlySpan<SprayCarInput> cars)          // index 0 = joueur, i + 1 = adversaire i
    SprayRates Rates(int car, int wheel)                            // dernier Step
    int PuffCount(int car);  SprayPuff Puff(int car, int k)         // k = 0 : la plus ancienne
    float Concentration(Vector3 pointMeters, int excludedCar)       // kg/m³
    float WindscreenIntake(Vector3 pointMeters, Vector3 velocityMps, int excludedCar)   // kg/m²/s
```

## Constantes (`SprayPlumeSettings`, propriétés `init`, défaut `Default*`)

| Nom | Défaut | Rôle |
|---|---|---|
| `GrooveDrainageM2PerS` | 0,05 | eau évacuée par les rainures, par mètre de largeur |
| `MistFractionMax` | 0,05 | part maximale de brume |
| `DropDiameterMeters`, `CriticalWeber` | 1e-3, 12 | fragmentation |
| `AirDensityKgPerM3`, `SurfaceTensionNPerM` | 1,2, 0,072 | |
| `EmitIntervalSeconds`, `MinPuffKg` | 0,1, 0,01 | |
| `WakeCarryRatio`, `VelocityDecaySeconds` | 0,6, 0,8 | sillage |
| `InitialRadiusMeters`, `TurbulentDiffusivityM2PerS` | 0,5, 0,5 | |
| `MassDecaySeconds`, `MaxAgeSeconds`, `RiseRatio` | 2,5, 6, 0,5 | |
| `ExtinctionM2PerKg`, `CollectionEfficiency` | 30, 0,5 | |

## Formules

- `Split` : entrée non finie ou négative → `(0, 0, 0)`. `V_c = √(We_c·σ_s/(ρ_a·d))` (= 26,833 m/s). `q = h·V`. `f_jet = q > 0 ? min(1, q_g/q) : 1`. `f_mist = MistFractionMax · smoothstep(0,5·V_c, 2·V_c, V)`. Étrave `(1−f_mist)(1−f_jet)·ṁ`, jet `(1−f_mist)·f_jet·ṁ`, brume `f_mist·ṁ`.
- `Step` : par voiture, `V = |VelocityMps|`, `Rates(car, w) = Split(SprayKgPerS[w], WaterDepthMeters[w], V)`. Ordre : (1) chaque bouffée vieillit de `dt` ; retirée si âge > `MaxAgeSeconds` ; (2) `masse += Σ brume·dt`, `depuis += dt` ; si `depuis ≥ EmitIntervalSeconds` : `depuis −= EmitIntervalSeconds` (0 si encore ≥) ; si `masse ≥ MinPuffKg`, bouffée d'âge 0 : `c0 = Position + Orientation·RearEmitterBodyMeters`, `u0 = WakeCarryRatio·VelocityMps`, `m0 = masse`, puis `masse = 0`. Anneau de `PuffsPerCar` : la plus ancienne est remplacée. Voitures au-delà de `cars.Length` : bouffées gardées et vieillies, sans émission.
- Bouffée d'âge `t` : `σ = σ0 + √(2·K·t)`, `m = m0·e^(−t/τ_m)`, `u = u0·e^(−t/τ_u)`, `c = c0 + u0·τ_u·(1 − e^(−t/τ_u)) + (0, 0, RiseRatio·(σ − σ0))`, `OpticalDepth = ExtinctionM2PerKg·m/(2π·σ²)`.
- `Concentration` : Σ sur les voitures ≠ `excludedCar` de `m/((2π)^1,5·σ³)·exp(−d²/(2σ²))`, terme ignoré si `d > 4σ`.
- `WindscreenIntake` : `η·C·|v − ū|`, `ū` moyenne des `u` pondérée par les termes de `C` ; 0 si `C = 0`.

## Cas de référence (écart relatif 1e-4)

| Appel | Résultat (étrave, jet, brume) |
|---|---|
| `Split(16,5, 0,001, 55)` | 1,425 ; 14,25 ; 0,825 |
| `Split(12, 0,002, 20)` | 0 ; 11,95709 ; 0,042908 |
| `Split(36, 0,003, 40)` | 20,23093 ; 14,45066 ; 1,318404 |
| `Split(5, 0, 0)` ; `Split(NaN, …)` | 0 ; 5 ; 0 ; puis 0 ; 0 ; 0 |

Bouffée : voiture 1 en `(0,0,0)`, identité, vitesse `(55,0,0)`, émetteur `(−2,3, 0, 0,6)`, 4 roues à `16,5` kg/s et `0,001` m ; voiture 0 immobile et sèche. Un `Step(0,1)`, puis dix `Step(0,1)` avec la voiture 1 sèche (immobile) → une bouffée, âge 1,0 :
`m0 = 0,33` ; `σ = 1,5` ; `m = 0,221206` ; centre `(16,53627, 0, 1,1)` ; `u = (9,45466, 0, 0)` ; `OpticalDepth = 0,469413` ; `Concentration(centre, 0) = 0,0041615` ; à 1 m latéral `0,0033323` ; `Concentration(centre, 1) = 0` ; `WindscreenIntake(centre, (30,0,0), 0) = 0,042750`.
