# Prompt 02 — Surface, film d'eau, météo et pluie sur les vues

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-bascule.md](contrat-bascule.md).

- Objectif : `RacingCarSurface`, `RacingCarWaterFilm`, `ARacingEnvironment` et `ARacingRain` lisent `view.surface` et `view.weather_fx` ; `RacingWeather::Step` et les intégrations de surface disparaissent.
- Fichiers de départ : `RacingCarSurface.cpp` (15-77), `RacingCarWaterFilm.cpp` (50-60), `RacingEnvironment.cpp` (25-42, 207-286), `RacingRain.cpp` (117-134) ; tests `Tests/CarSurfaceTest.cpp` (« RacingGame.Car.Surface »), `Tests/` « Environment.Weather » et « Clouds.Coverage » : les cas qui testaient une règle déplacée sont retirés (la règle est testée par l'hôte), ceux qui testent l'application restent.
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`.
- Critère de sortie : build et tests verts ; aucune constante de gain de surface ni de lissage météo dans ces fichiers. Essai en jeu à lister : saleté et disques, nuages, mirage, pluie à 30 et 200 km/h.
