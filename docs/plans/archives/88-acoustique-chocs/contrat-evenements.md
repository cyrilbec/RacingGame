# Contrat — événements de choc et état de frottement

Ajouts à `src/RacingGame.Session/PhysicsSession.cs` (types en tête de fichier, l.10-11) et à `RacingGame.Audio`. Les appels existants du constructeur positionnel restent valides.

```csharp
// RacingGame.Session
public enum SimulationAudioEventKind : byte { GearShift, Backfire, Impact, WheelImpact }   // ajout en fin
public enum ImpactCause : byte { Body, Ground, BumpStop, Landing, KerbStrike }
public readonly record struct ImpactDetail(
    DamageZone Zone,               // zone de la caisse touchée (Body, Ground) ; Floor pour une roue
    byte Wheel,                    // 0 FL, 1 FR, 2 RL, 3 RR ; 255 pour la caisse
    ImpactCause Cause,
    Vector3 ContactPointMeters,    // monde ISO 8855 (x avant, y gauche, z haut) ; position de la roue pour un choc de roue
    float DeltaVMps);              // carrosserie : |ΣJ| / masse ; roue : vitesse de suspension au déclenchement
public readonly record struct SimulationAudioEvent(long Attempt, long Tick, SimulationAudioEventKind Kind, float Strength)
{
    public ImpactDetail Detail { get; init; }
}
public readonly record struct ChassisScrapeState(bool Active, float SlideSpeedMps, float NormalForceNewtons,
    DamageZone Zone, Vector3 ContactPointMeters);
// PublishedStep : nouvelle propriété init `ChassisScrapeState Scrape`, celle du dernier pas.
```

```csharp
// RacingGame.Audio (AudioContracts.cs)
public enum AudioEventKind : byte { GearShift, Backfire, Impact, WheelImpact }              // ajout en fin
// AudioDiscreteEvent : propriété init `ImpactDetail Detail`, recopiée par AudioRuntime.Update (~l.55-67).
// AudioVehicleState : paramètre final optionnel `ChassisScrapeState Scrape = default`, rempli par AudioRuntime.Map.
```

- `AudioRuntime.Update` convertit `WheelImpact` en `AudioEventKind.WheelImpact` (le `_ => Impact` actuel ne doit plus l'absorber).
- `StudioAudioMapper` ne mappe ni `Impact` ni `WheelImpact` : le scénario « Impacts have no Studio event » reste vrai.
- Force (`Strength`) dans [0, 1], finie. Une valeur non finie devient 0 à la lecture (règle existante).
