# Contrat — détecteur de chocs de roue

Classe `RacingGame.Session.WheelImpactDetector`, appelée à chaque pas physique par `PhysicsSession.AdvanceCore`, juste après `ChassisImpactDetector`. Thread physique : aucune allocation après construction, aucun verrou. Lit la télémétrie seule.

```csharp
public sealed class WheelImpactDetector
{
    public WheelImpactDetector(ReadOnlySpan<float> travelMeters, ReadOnlySpan<float> bumpStopEngagementMeters); // 4 roues FL, FR, RL, RR
    // Écrit au plus un événement par roue et par pas dans `queue` (TryWrite, perte acceptée si pleine).
    public int Process(double timeSeconds, in PhysicsTelemetry telemetry, long attempt, long tick, SimulationAudioEventQueue queue);
    public void Reset();
}
```

- `bumpStopEngagementMeters` : `BumpStopEngagementTravelFraction × TravelMeters` si `BumpStopForceN > 0`, sinon `0,95 × TravelMeters` (spec de suspension de chaque essieu, `Contracts/VehicleComponentSpecs.cs` ~l.150-190).
- `c` = `SuspensionCompressionMeters` (0 détente), `v` = vitesse de **compression** (> 0 en compression). Vérifier le signe de `SuspensionSpeedMps` (`VehicleSimulator.cs` ~l.407) et l'inverser si besoin ; l'écrire dans les Acquis.

## Règles par roue (priorité Landing > BumpStop > KerbStrike, un seul événement par pas)

- **BumpStop** : `cPrev < cE ≤ c` et `v ≥ 0,25` → `Strength = clamp(v / 1,5, 0, 1)`.
- **Landing** : `HasContact` faux pendant au moins `0,08 s` puis vrai, et `v ≥ 0,3` → `Strength = clamp(v / 2,0, 0, 1)`.
- **KerbStrike** : `HasContact`, `Surface == Curb` alors que la surface du pas précédent ne l'était pas, `v ≥ 0,3` → `Strength = 0,7 × clamp(v / 1,2, 0, 1)`. Rester sur le vibreur ne déclenche rien : le grondement reste à `CabinVibrationSynth`.
- **Réfractaire** : 0,12 s par roue après un événement émis (tout candidat est ignoré).
- Événement : `Kind = WheelImpact`, `Detail = new(DamageZone.Floor, wheel, cause, w.ContactPositionMeters, v)`.

## Cas de référence (à 400 Hz **et** 1 000 Hz)

1. Course 0,12 m, fraction 0,85 (`cE` = 0,102) ; `c = 0,05 + 0,6·t`, plafonné à 0,115 et tenu 1 s : un seul BumpStop, `Strength` 0,4 ± 1e-4.
2. `c = 0,102 + 0,01·sin(2π·10·t)` de t = 0,05 à 1,05 s : exactement 5 BumpStop, `Strength` 0,4189 ± 6e-3 (v fourni à l'entrée = `0,1·2π·cos(2π·10·t)`, échantillonné au pas).
3. En l'air 0,2 s puis contact avec v = 1,2 : un Landing, `Strength` 0,6 ; en l'air 0,05 s : aucun.
4. TarmacDry → Curb avec v = 0,6 : un KerbStrike, `Strength` 0,35 ; puis 1 s sur Curb, v oscillant à ± 0,6, `c < cE` : aucun autre.
5. Quatre roues, 20 s d'entrées déterministes variées : 0 octet alloué, mêmes événements sur deux exécutions.
