# Chantier « saisons, Road Atlanta » — contexte

Jamais lu par un prompt. Conception du chantier : `docs/plans/87-heure-date-ciel/contexte.md` (ou son archive) ; suite : plan 92.

## Faits établis (2026-12-07, avant exécution des plans 86 à 90)

- Godot : feuillage `Track/Vegetation.gdshader` et `Foliage.gdshaderinc` (pas d'uniforme de teinte), imposteurs `Track/VegetationImpostor.gdshader`, herbe `GrassBlades.gdshader` et `GrassCommon.gdshaderinc` (`tint`), humidité par uniforme global `rg_offroad_wetness` (`WeatherLook.cs` l.13, l.82).
- Unreal : `RacingVegetation.cpp` (Nanite, sans imposteurs, l.24), `RacingGrass.h` ; import `tools/unreal/rg_vegetation_import.py`.
- Cuisson : `tools/content/blender/vegetation/impostor.py`, `build-vegetation.ps1`.
- Météo : préréglages `HostWeatherPreset` (Dry, Constant, PassingShower, SettlingRain, Drying, Random) ; `AirTemperatureC` tiré de la chronologie météo (20 °C par défaut, `WeatherPublisher.cs` l.72-75) ; `heat_haze01` = clamp((T − 18)/17) (`WeatherFxPublisher.cs` l.57).
- Essences de Road Atlanta : loblolly_pine, laurel_oak, slender_oak, tulip_poplar, sweetgum, hickory, slash_pine, scrub.

## Décisions

- 2026-12-07 : saisons en deux plans. Le 91 couvre les données et les modèles des cinq circuits, plus le contenu de Road Atlanta ; le 92 couvre le contenu d'Imola, de la Floride et de Long Beach, avec les forêts lointaines, après l'essai de Road Atlanta. Raison : un plan ne peut pas s'arrêter pour attendre un essai en jeu.
- 2026-12-07 : feuillage progressif par seuil de transparence par carte (sans contenu) ; mesh nu seulement sous 10 % de feuillage ; choix du mesh au chargement, paramètres de shader à chaque image.
- 2026-12-07 : météo proposée, jamais imposée. Le bouton « Proposer d'après le climat » et un recalcul automatique au changement de date ou de circuit (interrupteur) écrivent dans les options visibles, qui restent modifiables.
- 2026-12-07 : réglage F+22 « Végétation saisonnière », interrupteur actif ; coupé, la végétation reste celle d'aujourd'hui.

## Contenu chiffré (à corriger par la sonde B)

Plan 91 : 12 variantes nues (tulipier, liquidambar, caryer et chêne élancé, 3 chacun), chacune en 3 LOD avec un imposteur Godot et un maillage Nanite Unreal, plus 5 palettes (tulipier, liquidambar, caryer, chêne élancé, chêne laurier). Plan 92 : 10 variantes nues (platane, peuplier d'Italie), 2 palettes, la floraison du jacaranda, la pousse du chêne de Virginie et les forêts lointaines.
