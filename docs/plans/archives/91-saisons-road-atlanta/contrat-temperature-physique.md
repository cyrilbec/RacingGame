# Contrat : température saisonnière dans la physique

Lu par les prompts 01, 13, 14 et 15. Décision du 2026-12-08 : la température choisie (ou proposée par le climat) alimente aussi la physique ; seul lecteur physique : l'évaporation de l'eau.

## Code existant (`main` au 2026-12-08, à confirmer au prompt 01)

- `TrackWaterState.EvaporationMmPerHour` (`src/RacingGame.Physics/Track/TrackWaterState.cs`, l.~221) : `E = EvaporationMmPerHourAt20C · (1 + 1,5·(1 − nuages)) · 2^((T − 20)/10) · (1 − min(1, pluie / EvaporationRainSuppressionMmPerHour))`, en mm/h ; `UpdateOffRoad` : bas-côté `dD/dt = (pluie − E − OffRoadInfiltrationMmPerHour)/3,6e6` m/s, borné à [0, `OffRoadHoldMeters`].
- Défauts de `TrackWaterSettings` : `EvaporationMmPerHourAt20C` 0,6 ; `EvaporationRainSuppressionMmPerHour` 1 ; `OffRoadInfiltrationMmPerHour` 3 ; `OffRoadHoldMeters` 2 mm. `Reset(InitialTrackWater.Soaked)` : bas-côté 1,5 mm.
- `WeatherPresets` (`src/RacingGame.Physics/Weather/WeatherPresets.cs`) : clé à `DryAirC − AirCPerIntensity·intensité`, `DryAirC` 18, `AirCPerIntensity` 0,06. `WeatherTimeline.Dry` : une clé à 20 °C.
- `HostConditionsExtensions.ToReplay` (`src/RacingGame.Host/HostConditionsExtensions.cs`, l.12) : `Dry` et `TimeScale` 1 ⇒ `WeatherTimeline.Dry`, sinon `WeatherPresets.Create`.

## Ajouts

- `WeatherPresets.Create(WeatherPreset preset, float intensity, uint seed, double timeScale, float dryAirC)` : clé à `dryAirC − 0,06·intensité`. `dryAirC` non fini ou hors [−30, 60] : `ArgumentOutOfRangeException`. La surcharge à quatre paramètres appelle celle-ci avec 18.
- `HostConditions.AirTemperatureC` : `float? { get; init; }` (sur le modèle de `Wind`). `null` : comportement d'aujourd'hui, au bit près.
- `ToReplay` : raccourci `WeatherTimeline.Dry` seulement si `AirTemperatureC` est `null` ; sinon `Create(..., AirTemperatureC.Value)`, `Dry` compris.
- `WeatherSettings.Temperature` (`src/RacingGame.Frontend/Settings/WeatherSettings.cs`) : entier, défaut 20, borné à [−5, 45] par `Normalized()` ; porte l'option `weather.temperature`. `HostSettings.Conditions` (`src/RacingGame.Host/HostSettings.cs`, l.72) pose `AirTemperatureC = s.Temperature`.
- Replays : les clés enregistrées portent déjà la température (`ReplayConditions`), rien à changer.
- Pas de variation de la température pendant la session (courbe diurne) : hors périmètre.

## Cas de référence (contrôle « eau sur la piste : température saisonnière »)

| Cas | Attendu |
|---|---|
| `HostConditions(Constant, 50, 0, 1, FromWeather, null) { AirTemperatureC = 30 }`, `ToReplay().Weather.Evaluate(0).AirTemperatureC` | 27 ± 1e-4 |
| même chose sans `AirTemperatureC` | 15 ± 1e-4 |
| `HostConditions.Dry.ToReplay().Weather` | `ReferenceEquals` `WeatherTimeline.Dry` (20 °C) |
| `HostConditions.Dry with { AirTemperatureC = -5 }`, `Evaluate(0)` | −5 ± 1e-4 |
| `PassingShower`, `AirTemperatureC` 10, `Evaluate(600)` (intensité 60) | 6,4 ± 1e-4 |
| `Create(p, i, s, 1)` et `Create(p, i, s, 1, 18)` pour `Constant` 50, `PassingShower`, `SettlingRain`, `Drying`, `Random` graine 42 | clés égales (égalité exacte) |
| `dryAirC` NaN, 61, −31 | `ArgumentOutOfRangeException` |

Évaporation, valeurs calculées à la main : `TrackWaterState` des scénarios d'eau (route droite de 1 000 m, réglages par défaut), chronologie `new WeatherTimeline([new WeatherKey(0, 0, 0.5f, T)], 20)`, `Reset(Soaked)`, 15 s simulées au pas de 1/400 s (300 s de météo). `E(T) = 1,05·2^((T − 20)/10)` mm/h ; bas-côté final `1,5 − (E + 3)/12` mm, ± 0,001 mm.

| T (°C) | E (mm/h) | Bas-côté après 300 s (mm) |
|---|---|---|
| −5 | 0,18562 | 1,2345 |
| 18 | 0,91408 | 1,1738 |
| 20 | 1,05 | 1,1625 |
| 45 | 5,93970 | 0,7550 |

Film sur la chaussée : réglage du séchage de `TrackWaterScenarios.Drying` (I 50 pendant 900 s puis 0, nuages 0,5), température de toutes les clés à T ∈ {0, 18, 35}, chronologie au facteur de temps 10, au plus 180 min de météo : les trois sèchent (film < 0,05 mm à la station 500, décalage 5) et les durées décroissent strictement avec T.
