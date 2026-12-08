# Contrat : horloge de séance (`RacingGame.Frontend/Sky/SessionClock.cs`)

```csharp
public sealed class SessionClock {
    public static readonly int[] Rates = [1, 2, 5, 10, 30, 60];
    public SessionClock(DateTime startUtc, int rate, TimeZoneInfo zone);
    public DateTime UtcAt(double simulatedSeconds);            // startUtc + simulatedSeconds × rate
    public (int DayNumber, float LocalMinutes, bool Dst, int UtcOffsetMinutes) LocalAt(double simulatedSeconds);
}
public struct SkyStepper {                                       // décide quand republier le ciel
    public bool ShouldPublish(double sunAzDeg, double sunElevDeg, double realSeconds); // vrai au premier appel, puis si écart angulaire ≥ 0,05° ou ≥ 2 s depuis la dernière publication
}
```

- `SkyPublisher` : instant de `SessionClock.UtcAt(view.SimulatedSeconds)` ; recalcule l'éphéméride à chaque image (peu coûteux), mais ne recopie les champs de ciel dans la vue que si `SkyStepper.ShouldPublish` est vrai ; les champs d'heure locale sont publiés à chaque image.
- Rejeu : `ReplayConditions` gagne `SkyStartUtcTicks` (long), `SkyRate` (int), `SkyMode` (byte), en fin de structure, version du format + 1. Ancien fichier : mode 0 (Actuel).

## Cas de référence (`SessionClockScenarios.cs`, contrôle « ciel : horloge de séance »)

| Cas | Attendu |
|---|---|
| départ 2026-06-21 20:00 EDT, ×60, 600 s simulées | 2026-06-22 06:00 EDT, jour suivant |
| départ 2026-11-01 01:30 EDT, ×10, 360 s | 02:30 locale → 01:30 EST, `Dst` faux, −300 (UTC continu : +3 600 s) |
| ×1, 0 s | instant de départ exact |
| `SkyStepper` : azimut +0,04° à 1 s | faux ; +0,06° à 1 s : vrai ; +0° à 2,1 s : vrai |
| rejeu d'une séance ×30 à 600 s | `Sky.SunDirection` identique au bit près à l'enregistrement |
| ancien fichier de rejeu | `Sky.Mode` = 0 |
