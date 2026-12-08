# Contrat — détecteur de chocs de carrosserie et de frottement

Classe `RacingGame.Session.ChassisImpactDetector`, appelée à chaque pas physique par `PhysicsSession.AdvanceCore` à la place des lignes ~398-400. Thread physique : aucune allocation après construction, aucun verrou, aucune I/O. Ne lit que la télémétrie : la physique reste identique au bit.

## Entrée et sorties

```csharp
public readonly record struct ChassisImpactInput(double TimeSeconds, float DtSeconds, Vector3 ImpulseNewtonSeconds,
    bool SoilContact, Vector3 PositionMeters, Quaternion Orientation, Vector3 VelocityMps, float MassKg, DamageState? Damage);
public sealed class ChassisImpactDetector
{
    public bool Process(in ChassisImpactInput input, long attempt, long tick, out SimulationAudioEvent impact); // true = un Impact à écrire
    public ChassisScrapeState Scrape { get; }   // état après le dernier Process
    public void Reset();                        // nouvelle tentative
}
```

`ImpulseNewtonSeconds` = `PhysicsTelemetry.ChassisImpulseNewtonSeconds` : impulsion reçue par la caisse pendant le pas. Vérifier son repère dans `VehicleSimulator.Chassis.cs` (~l.306) ; s'il est déjà local, ne pas le tourner et l'écrire dans les Acquis. `F = |J| / Dt` (N).

## Constantes

`OnsetForceN = 8 800` (22 N·s à 400 Hz), `ContactForceN = 200`, `QuietSeconds = 0,05`, `WindowSeconds = 0,03`, `RefractorySeconds = 0,10`, `RetriggerRatio = 3`, `MeanTauSeconds = 0,05`, `ScrapeDelaySeconds = 0,10`, `ScrapeForceN = 500`, `ScrapeOnMps = 1,0`, `ScrapeOffMps = 0,5`, `DvRefMps = 0,3`, `DvMaxMps = 15`, demi-longueur `2,3 m`, demi-largeur `1,0 m`.

## Automate (à chaque pas, `FMean` = moyenne exponentielle de F, τ = 0,05 s, valeur d'avant le pas pour les tests)

- **Repos** : `F ≥ ContactForceN` → **Contact** (`tContact = t`). Si de plus `F > OnsetForceN` → **Cumul**.
- **Contact** : `F > max(OnsetForceN, RetriggerRatio·FMean)` et `t − tEmis ≥ RefractorySeconds` → **Cumul**. `F < ContactForceN` pendant `QuietSeconds` → **Repos** (frottement inactif).
- **Cumul** : `t0` = premier pas ; `ΣJ += J` chaque pas (premier compris) ; au premier pas où `t − t0 ≥ WindowSeconds` : émettre, `tEmis = t`, → **Contact**.
- Émission : `Δv = |ΣJ| / MassKg`, `Strength = clamp(log10(1 + Δv/DvRefMps) / log10(1 + DvMaxMps/DvRefMps), 0, 1)`.
- Zone : si `Damage` publié et une `LastEventEnergyJ` > 0 → la zone de plus grande énergie. Sinon `c = −normalize(Rotate(conj(q), ΣJ))` (côté touché, repère caisse) ; `c.z < −0,7` ou (`SoilContact` et `c.z < −0,5`) → `Floor` ; `c.z > 0,7` → `Roof` ; sinon `θ = atan2(c.y, c.x)` en degrés : `|θ| ≤ 30` Front ; `]30, 60]` FrontLeft ; `]60, 120]` Left ; `]120, 150]` RearLeft ; `|θ| > 150` Rear ; `[−60, −30[` FrontRight ; `[−120, −60[` Right ; `[−150, −120[` RearRight.
- Cause : `Floor` et `SoilContact` → `Ground`, sinon `Body`. `Wheel = 255`, `DeltaVMps = Δv`.
- Point : `e = normalize(c.x, c.y)`, `r = 1/sqrt((e.x/2,3)² + (e.y/1,0)²)`, local `(r·e.x, r·e.y, 0)` ; `Floor` → `(0, 0, −0,3)` ; `Roof` → `(0, 0, 0,6)` ; monde = `Position + Rotate(q, local)`.
- Frottement actif : état Contact ou Cumul, `t − tContact ≥ ScrapeDelaySeconds`, `FMean ≥ ScrapeForceN`, glissement `≥ ScrapeOnMps` (inactif sous `ScrapeOffMps` ou au retour au Repos). `n` = direction horizontale de `J` du pas (la précédente si `J = 0`) ; glissement = `|v − (v·n)n|` ; `NormalForceNewtons = FMean` ; zone et point par les règles ci-dessus appliquées à `−n`.

## Cas de référence (masse 1 300 kg, à 400 Hz **et** 1 000 Hz, ε = 1e-3)

1. F = 50 kN pendant 10 ms puis 0 : un seul Impact, `Strength` 0,2099, `DeltaVMps` 0,3846.
2. F = 400 kN pendant 30 ms : un Impact, `Strength` 0,8796.
3. 20 kN pendant 20 ms puis 3 000 N pendant 2 s, v = (10, 0, 0), J vers (0, −1, 0), lacet 0 : un seul Impact (zone Left) ; frottement actif de ~0,1 s à 2,02 s, glissement 10, `NormalForceNewtons` 3 000 ± 50 après 0,5 s ; inactif au plus `QuietSeconds` + un pas après l'arrêt.
4. Cas 3 et, à t = 1 s, 15 kN pendant 10 ms : exactement un second Impact, `Strength` 0,1096.
5. F = 8 000 N pendant 1 s : aucun Impact, frottement actif.
6. Deux chocs du cas 1 séparés de 0,2 s : deux Impacts.
7. Zones : lacet 90°, J vers (0, −1, 0) → Front ; lacet 0, J vers (0, −1, 0) → Left ; lacet 0, J vers (1, 1, 0) → RearRight.
8. 20 s de séquences mêlées : 0 octet alloué (`GC.GetAllocatedBytesForCurrentThread`), résultats identiques sur deux exécutions.
