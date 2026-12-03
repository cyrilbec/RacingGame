# Prompt 05 — Gerbe sur le pare-brise du suiveur

Modèle : Haiku, thinking medium

- Objectif : transmettre `FrameView.WindscreenSprayKgPerM2PerS` au modèle de pare-brise du client, qui reçoit aujourd'hui `0f`.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/WindscreenRain.cs` (~150 : dernier argument `0f` de `_water.Step`) ; `src/RacingGame.Client/Vehicle/VehicleView.Cockpit.cs` (~60 `SetRainRate`) ; `src/RacingGame.Client/RacingGameRoot.Presentation.cs` (~49, appel de `SetRainRate`) ; `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`ReadElsewhere`).
- À faire :
  1. `WindscreenRain` : propriété `SprayKgPerM2PerS` (comme `RainRateMmPerH`), passée à `_water.Step` à la place de `0f`.
  2. `VehicleView.Cockpit.cs` : `internal void SetWindscreenSpray(float kgPerM2PerS)` sur le modèle de `SetRainRate`.
  3. `RacingGameRoot.Presentation.cs` : à côté de `car.SetRainRate(...)`, `car.SetWindscreenSpray(view.WindscreenSprayKgPerM2PerS)` (même source `FrameView` que la météo).
  4. Retirer de `ReadElsewhere` l'exception `plan 40 : lu au prompt 05`.
  5. Scénario « gerbe : pare-brise reçu » dans `src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs` (méthode nouvelle, enregistrée dans `Program.cs` près des autres « pare-brise ») : `WindscreenWater` sans pluie, 2 s à `0,04` kg/m²/s puis 2 s à 0 : la quantité d'eau sur la vitre croît pendant la gerbe et vaut 0 sans gerbe ni pluie au départ. S'inspirer de `FilmAndTrails` (~307).
- Itération : `RG_ONLY="pare-brise|frontière"`.
- Critère de sortie : headless complet vert ; client compilé.
- Essai en jeu : suivre une voiture à 5 m sous la pluie : pare-brise saturé sans balais ; à 50 m, apport faible.
