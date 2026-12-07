# Contrat : modèle de nuit (`RacingGame.Frontend/Sky/`)

Étend `SkyLightModel` (plan 87) ; nouvelles constantes : `MoonBoost = 40`, `MoonZenithLux = 0.27`, `AirglowLux = 0.002`, `MoonSkyDiffuseFraction = 0.25`, `EvFloor` passe de 3 à **5**, `EmissiveK = 0.35`.

```csharp
public readonly record struct NightSky(float MoonDisc, float MoonIlluminanceRel, Vector3 MoonColor, float StarVisibility, float EmissiveScale);
public static class NightSkyModel {
    public static NightSky Compute(double sunElevDeg, double moonElevDeg, double moonPhaseAngleDeg, double altitudeM, double turbidityBeta);
    public static Quaternion CelestialRotation(DateTime utc, double latDeg, double lonDeg, double northBearingOfXDeg); // équatorial J2000 → monde ISO
    public static bool HeadlightsOn(double sunElevDeg, float rain01, float fogDensity); // e < 3 ou pluie > 0,2 ou brouillard ≥ 0,0016
    public static bool TrackLightsOn(double sunElevDeg); // e < 2
}
```

## Formules

1. Loi de phase (Krisciunas et Schaefer 1991) : `f(α) = 10^(−0.4·(0.026|α| + 4e−9·α⁴))`.
2. `MoonDisc = smoothstep(−0.8, 0.8, e_m)` ; `En = MoonZenithLux · f(α) · Tvert(e_m)/Tvert(90) · MoonDisc` (`Tvert` du plan 87, canal 550 nm).
3. `MoonIlluminanceRel = MoonBoost·En / (SolarIlluminanceLux·Tvert(48))`.
4. `MoonColor = (0.70, 0.80, 1.00) ⊙ T(e_m)/T(90)`, normalisée au canal maximal.
5. Éclairement de nuit ajouté à `E` du plan 87 : `En_scène = MoonBoost·(En·max(sin e_m, 0) + MoonSkyDiffuseFraction·En + AirglowLux)` ; `SkyIlluminanceRel += MoonBoost·(MoonSkyDiffuseFraction·En + AirglowLux)/17000`. Puis `SceneEv`, `TargetEv`, `ExposureOffsetEv` comme au plan 87.
6. `StarVisibility = (1 − smoothstep(−15, −6, e_soleil)) · (1 − 0.7·k·smoothstep(0, 30, e_m))`, `k = (1 + cos α)/2`.
7. `EmissiveScale = 2^(ExposureOffsetEv·(1 − EmissiveK))` (≤ 1) : émissifs multipliés par lui, exposition inchangée.
8. `CelestialRotation` : image des vecteurs équatoriaux (α = 0, δ = 0), (α = 90°, δ = 0), (δ = 90°) par angle horaire `H = θ_local − α` (Meeus 12.4, 13.5, 13.6, sans réfraction) puis `SkyGeometry.WorldDirection` ; quaternion de la matrice obtenue.

## Cas de référence (altitude 0, β = 0,08)

| Cas | Attendu | Tol. |
|---|---|---|
| `f(0)`, `f(90)` | 1 ; 0,0910 | 1e-3 |
| soleil −30°, lune 90°, α = 0 | `MoonIlluminanceRel` 1,215e-4 ; `ExposureOffsetEv` −8,81 ; `StarVisibility` 0,30 | 2 %, 0,05, 0,01 |
| soleil −30°, lune −10° | `MoonDisc` 0 ; `ExposureOffsetEv` = 5 − RefEv = −10,02 ; `StarVisibility` 1 ; `EmissiveScale` 0,0110 | 0,05, —, 3 % |
| soleil 48° | identique au plan 87 (`Reference`) | 1e-6 |
| Polaris (α 37,95°, δ 89,264°), Road Atlanta, 2026-06-21 04:00 UTC | élévation 34,15° ; azimut 0° | 0,6°, 1,2° |
| `HeadlightsOn(10, 0, 0.00053)` ; `(2, 0, …)` ; `(30, 0.5, …)` | faux ; vrai ; vrai | — |

Le cas du plan 87 « e = −20 » de `SkyLightScenarios.cs` passe à `ExposureOffsetEv` = −10,02 (plancher 5) : seul changement autorisé à ce fichier.
