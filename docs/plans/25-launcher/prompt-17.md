# Prompt 17 — Scripts d'outils Godot et retrait de l'ancien menu

Modèle : Haiku, thinking medium

- Objectif et périmètre : migrer vers `StartMenu.tscn` et son API (`SetOption`, `GetOptionValue`, `StartSession`) les quatre scripts restants : `tools/measure_windscreen_gpu.gd`, `tools/capture_track_render.gd`, `tools/capture_car_render.gd`, `tools/bake_far_height.gd` ; mêmes véhicule, spéciale, conditions et qualité qu'avant. Puis supprimer `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `src/RacingGame.Client/VehicleSelectionMenu.tscn` et la ligne de `frontiere-acces.txt` qui les concerne, s'il y en a une.
  - Correspondances : celles du prompt 07 (`%Vehicles` → `session.vehicle`, `%Stages` → `session.stage`, `%StartButton` → `StartSession()`, `%RenderQuality` → `render.quality`). Un `--quality` passé par les scripts `.ps1` reste prioritaire et inchangé.
- Fichiers de départ : les quatre scripts ci-dessus, leurs lanceurs `tools/capture-track-render.ps1`, `tools/capture-car-render.ps1`, `tools/bake-far-height.ps1`, `src/RacingGame.Client/StartMenu.cs`, un script déjà migré au prompt 07 comme modèle (`tools/verify_imola_stage.gd`).
- Exécuter chaque lanceur `.ps1` une fois (`measure_windscreen_gpu.gd` directement avec la console Godot), une instance de Godot à la fois ; un script déjà rouge avant migration (`git stash`) est signalé, pas corrigé.
- Scénarios d'itération : aucun headless ; `RG_ONLY=frontière|architecture` en fin de prompt.
- Critère de sortie : plus aucune occurrence de `VehicleSelectionMenu` dans `tools/` ni `src/` ; les quatre scripts produisent leur sortie comme avant.
