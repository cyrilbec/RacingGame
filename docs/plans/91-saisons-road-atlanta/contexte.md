# Chantier « saisons, Road Atlanta » — contexte

Jamais lu par un prompt. Conception du chantier : `docs/plans/87-heure-date-ciel/contexte.md` (ou son archive) ; suite : plan 92.

## Faits établis (2026-12-07, avant exécution des plans 86 à 90)

- Godot : feuillage `Track/Vegetation.gdshader` et `Foliage.gdshaderinc` (pas d'uniforme de teinte), imposteurs `Track/VegetationImpostor.gdshader`, herbe `GrassBlades.gdshader` et `GrassCommon.gdshaderinc` (`tint`), humidité par uniforme global `rg_offroad_wetness` (`WeatherLook.cs` l.13, l.82).
- Unreal : `RacingVegetation.cpp` (Nanite, sans imposteurs, l.24), `RacingGrass.h` ; import `tools/unreal/rg_vegetation_import.py`.
- Cuisson : `tools/content/blender/vegetation/impostor.py`, `build-vegetation.ps1`.
- Météo : préréglages `HostWeatherPreset` (Dry, Constant, PassingShower, SettlingRain, Drying, Random) ; `AirTemperatureC` tiré de la chronologie météo (20 °C par défaut, `WeatherPublisher.cs` l.72-75) ; `heat_haze01` = clamp((T − 18)/17) (`WeatherFxPublisher.cs` l.57).
- Essences de Road Atlanta : loblolly_pine, laurel_oak, slender_oak, tulip_poplar, sweetgum, hickory, slash_pine, scrub.

## Faits établis (2026-12-08, premier prompt 01 bloqué)

- `AirTemperatureC` est lu par la physique : `TrackWaterState.EvaporationMmPerHour` (l.~221), facteur `2^((T − 20)/10)`, sur la chaussée et le bas-côté. Seul lecteur dans `RacingGame.Physics`.
- Les préréglages (`WeatherPresets.Key`) posent `18 − 0,06·I` °C ; `WeatherTimeline.Dry` (raccourci de `HostConditionsExtensions.ToReplay` pour `Dry` à l'échelle 1) pose 20 °C ; `WeatherPublisher` (l.72) retombe sur 20 °C sans chronologie. Les replays enregistrent la température de chaque clé.
- `SkyView.LocalDayNumber` et `LocalMinutes` existent dans `main` (plan 90, `FrameView.Sky.cs`, vue version 19), pas dans `feature/saisons-road-atlanta` (version 18), qui n'a pas reçu `main` depuis : le prompt 01 la fusionne.

## Décisions

- 2026-12-07 : saisons en deux plans. Le 91 couvre les données et les modèles des cinq circuits, plus le contenu de Road Atlanta ; le 92 couvre le contenu d'Imola, de la Floride et de Long Beach, avec les forêts lointaines, après l'essai de Road Atlanta. Raison : un plan ne peut pas s'arrêter pour attendre un essai en jeu.
- 2026-12-07 : feuillage progressif par seuil de transparence par carte (sans contenu) ; mesh nu seulement sous 10 % de feuillage ; choix du mesh au chargement, paramètres de shader à chaque image.
- 2026-12-07 : météo proposée, jamais imposée. Le bouton « Proposer d'après le climat » et un recalcul automatique au changement de date ou de circuit (interrupteur) écrivent dans les options visibles, qui restent modifiables.
- 2026-12-07 : réglage F+22 « Végétation saisonnière », interrupteur actif ; coupé, la végétation reste celle d'aujourd'hui.
- 2026-12-08 (utilisateur) : l'hypothèse « température visuelle seulement » est abandonnée ; la température saisonnière alimente aussi la physique, l'évaporation change avec la saison (× 32 entre −5 et 45 °C). Chemin : option `weather.temperature` → `WeatherSettings.Temperature` → `HostConditions.AirTemperatureC` → `WeatherPresets.Create(..., dryAirC)` → clés de la chronologie. Prompt 13 (scénarios, valeurs calculées à la main), prompt 14 (branchement), prompt 15 (revue du diff physique).
- 2026-12-08 : défaut de l'option à 20 °C. Partie sèche inchangée (20 °C) ; préréglages pluvieux à `20 − 0,06·I` au lieu de `18 − 0,06·I` (évaporation × 1,149), accepté avec l'effet physique. `AirTemperatureC` absent : identique au bit (scénarios existants).
- 2026-12-08 : température constante pendant la session (pas de courbe diurne dans la chronologie) ; à reprendre plus tard si le temps qui avance l'exige.

## Contenu chiffré (à corriger par la sonde B)

Plan 91 : 12 variantes nues (tulipier, liquidambar, caryer et chêne élancé, 3 chacun), chacune en 3 LOD avec un imposteur Godot et un maillage Nanite Unreal, plus 5 palettes (tulipier, liquidambar, caryer, chêne élancé, chêne laurier). Plan 92 : 10 variantes nues (platane, peuplier d'Italie), 2 palettes, la floraison du jacaranda, la pousse du chêne de Virginie et les forêts lointaines.
