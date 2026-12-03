# Prompt 14 — Scripts Godot sur SessionSetup et retrait de l'ancien menu

Modèle : Haiku, thinking medium

- Objectif et périmètre : migrer vers `SessionSetup` (`SetOption`, `GetOptionValue`, `StartSession`, prompt 13) tous les scripts `tools/*.gd` qui instancient `VehicleSelectionMenu.tscn` (liste et nœuds dans « Acquis » du prompt 02 ; dont `capture_track_render`, `capture_car_render`, `bake_far_height`, `measure_windscreen_gpu`), avec les mêmes véhicule, spéciale, conditions et qualité qu'avant ; puis supprimer `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `VehicleSelectionMenu.tscn` et leurs lignes éventuelles de `frontiere-acces.txt`.
  - Correspondances : `%Vehicles` → `SetOption("session.vehicle", id)` ; `%Stages` → `session.stage` ; `%StartButton` → `StartSession()` ; carburant → `session.fuel` (litres) ; météo → `weather.*` ; gomme → `session.rubber` ; `%RenderQuality` → `render.quality`. Une assertion qui lisait un nœud du menu appelle `GetOptionValue(id)`.
  - `tools/verify.ps1` : `RACINGGAME_USERDATA` pointé vers un dossier temporaire neuf pour chaque tâche Godot (aucun script n'écrit les réglages de l'utilisateur), supprimé ensuite.
  - `--quality` passé par les lanceurs `.ps1` reste prioritaire et inchangé.
- Fichiers de départ : `tools/verify_fuel_menu.gd` (~26, ~125), `tools/verify_imola_stage.gd` (~15-42), `tools/verify_wiper.gd` (~23-36), `tools/verify.ps1` (`New-GodotJob` ~329-367), `src/RacingGame.Client/Assembly/SessionSetup.cs`.
- Exécuter chaque script migré une fois (une instance de Godot à la fois) ; un script déjà rouge avant migration (`git stash`) est signalé, pas corrigé.
- Scénarios d'itération : aucun headless ; `RG_ONLY=frontière|architecture` en fin de prompt.
- Critère de sortie : plus aucune occurrence de `VehicleSelectionMenu` dans `tools/` ni `src/` ; scripts migrés verts.
