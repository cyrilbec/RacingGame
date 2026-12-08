# Contrat : options « Heure » du catalogue et du launcher

## Types (`RacingGame.Host.Contract.Launcher/OptionTypes.cs`)

- `OptionKind` : ajouter `Date = 5` et `Time = 6` en fin d'énumération (les valeurs existantes ne bougent pas).
- `Date` : `OptionValue.Number` = `DateOnly.DayNumber` ; bornes 2000-01-01 à 2099-12-31.
- `Time` : `OptionValue.Number` = minutes depuis minuit, 0 à 1435, pas de 5.

## Réglage (`HostSettings`)

```csharp
public enum HostTimeMode : byte { Current = 0, Date = 1 }
public sealed record TimeSettings(HostTimeMode Mode, int DayNumber, int LocalMinutes);
// défaut : (Current, DayNumber de 2026-06-21, 840)  → 14 h 00
```

Persisté avec les autres réglages, sur le modèle de `Weather` (`WriteWeather`).

## Entrées du catalogue (`OptionCatalog.Time.cs`, groupe `time`, libellé de groupe « Heure »)

| Id | Libellé | Genre | Application | Valeurs |
|---|---|---|---|---|
| `time.mode` | Moment | Choice | NextStart | `Current` « Actuel (rendu d'aujourd'hui) », `Date` « Date et heure choisies » |
| `time.date` | Date | Date | NextStart | `DayNumber` |
| `time.local` | Heure locale du circuit | Time | NextStart | `LocalMinutes` |

- Le texte d'unité de `time.local` indique le décalage et l'heure d'été du circuit choisi à la date choisie, par exemple « UTC−4, heure d'été » ou « UTC+1 » (calculé par `SiteClock`) ; circuit sans `site.json` : « site inconnu : rendu Actuel ».
- `time.date` et `time.local` sont désactivées (grisées) quand `time.mode` vaut `Current`, si le catalogue sait le dire ; sinon visibles et ignorées par l'hôte.

## Launcher (`src/RacingGame.Launcher/OptionReader.cs`, l.87-112)

- `Date` : `CalendarDatePicker` Avalonia, format jour/mois/année.
- `Time` : `TimePicker` Avalonia, 24 h, pas de 5 min.
