# Contrat : climat du lieu (`site.json`, bloc `climate`) et effets

```json
"climate": {
  "station": "<nom, identifiant>", "period": "1991-2020",
  "tMaxC": [12 valeurs], "tMinC": [12], "rainDays": [12], "cloudCover01": [12],
  "fogDays": [12], "turbidityBeta": [12], "sources": ["…"]
}
```

- Mois de janvier à décembre. `rainDays` : jours avec au moins 1 mm de pluie. `fogDays` : jours de brouillard. `turbidityBeta` : trouble d'Ångström à 1 µm (climatologie AERONET ou valeur publiée la plus proche).
- Sources : normales NOAA NCEI 1991-2020 pour Daytona Beach (USW00012834), Sebring ou Avon Park, Gainesville en Géorgie et Long Beach (USW00023129) ; normales 1991-2020 de Bologne pour Imola (Aeronautica Militare ou Arpae). Stations exactes à citer.
- Interpolation : valeur mensuelle au 15 du mois, linéaire en jour de l'année, circulaire (décembre → janvier).

## Modèles (`RacingGame.Frontend/Sky/ClimateModel.cs`)

- Température à l'heure `h` (heure locale décimale, `hr` = heure du lever par `SolarEphemeris`, 6 par défaut) : `g = 0.5 − 0.5·cos(π·(h − hr)/(15 − hr))` si `hr ≤ h ≤ 15` ; sinon `g = 0.5 + 0.5·cos(π·(h' − 15)/(24 + hr − 15))` avec `h' = h` si `h > 15`, `h + 24` sinon. `T = tMin + (tMax − tMin)·g`.
- Tirage : `u1, u2` = deux réels de [0, 1[ issus d'un hachage déterministe (FNV-1a 64 bits) de (`stageId`, `DayNumber`, `weather.seed`).
- Préréglage proposé (`pRain = rainDays / jours du mois`) : `u1 < 0.25·pRain` → `Constant` ; `< 0.6·pRain` → `SettlingRain` ; `< pRain` → `PassingShower` ; sinon `Dry`.
- Brume matinale : jour de brume si `u2 < fogDays / jours du mois` ; facteur `F` = 1 entre `hr − 1` et `hr + 1`, puis linéaire jusqu'à 0 à `hr + 3`, 0 ailleurs. Densité du brouillard (`WeatherLookModel`) × `(1 + 9F)`.
- Limpidité : `SkyLightModel` reçoit `turbidityBeta` du jour (au lieu de 0,08) ; densité de base du brouillard × `sqrt(β/0.08)`.
- Air chaud : `heat_haze01 = clamp((T − 18)/17, 0, 1) · SunDisc · clamp(sin e/0.5, 0, 1)`.

## Cas de référence (`ClimateScenarios.cs`, contrôle « ciel : climat »)

| Cas | Attendu |
|---|---|
| `tMax` [30 partout], `tMin` [20 partout], `hr` 6, h = 15 ; h = 6 ; h = 10,5 | 30 ; 20 ; 25 (± 1e-4) |
| janvier 10, février 20, le 30 janvier (jour 30) | 13,33 ± 0,05 (15 → 46 jours) |
| `pRain` 0 | `Dry` quel que soit le tirage |
| même graine, même jour, même circuit | même proposition |
| brume, h = `hr` ; `hr` + 2 ; `hr` + 4 | F = 1 ; 0,5 ; 0 |
| T = 35, soleil 60° ; T = 35, soleil −5° | `heat_haze01` 1 ; 0 |
