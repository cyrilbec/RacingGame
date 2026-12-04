# Prompt 16 — Scripts Godot sur SessionSetup et retrait de l'ancien menu

Modèle : Haiku, thinking medium

- Objectif et périmètre : migrer vers `SessionSetup` (prompt 15) les 20 scripts `tools/*.gd` qui chargent `VehicleSelectionMenu.tscn`, avec les mêmes véhicule, spéciale, conditions et qualité qu'avant ; puis supprimer `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs`, `VehicleSelectionMenu.tscn` et leurs lignes éventuelles de `frontiere-acces.txt`.
  - Correspondances (relevé du 2026-12-04) :

    | Nœud ou méthode du menu | Devient |
    |---|---|
    | `%Vehicles` (14 scripts) | `SetOption("session.vehicle", id)` |
    | `%Stages` | `SetOption("session.stage", id)` |
    | `%StartButton.pressed.emit()` | `StartSession()` |
    | `%RubberLevel`, `SelectedRubberLevel` | `session.rubber` |
    | `%WeatherPreset`, `%WeatherIntensity`, `%WeatherSeed`, `%WeatherScale`, `%WaterInitial` | `weather.preset`, `.intensity`, `.seed`, `.scale`, `.water` |
    | `%TireCompound`, `%FuelSlider`, `%DriverMass` | `session.compound`, `session.fuel` (litres), `session.driverMass` |
    | `menu.call("StartReplay", chemin)`, `%Status` (`verify_stage_replay`) | `StartReplay(chemin)`, `Status` |
    | lecture d'un nœud du menu dans une assertion | `GetOptionValue(id)` |

  - `verify_fuel_menu.gd` : bornes et persistance sont couvertes par « options : » ; garder ce qui vérifie la partie démarrée (carburant embarqué, conditions), supprimer le reste.
  - `verify_controls_ui.gd`, `verify_ffb_ui.gd` : supprimés (remplacés par « contrôles : », verts depuis le prompt 13) et retirés de `verify.ps1`. `verify_controls_simulator.gd`, `verify_tires_ui.gd` : partie démarrée par `SessionSetup` ; l'écran s'ouvre par `RacingGameRoot.OpenControls` (~242, rendu appelable par script jusqu'au prompt 21).
  - `--quality` passé par les lanceurs `.ps1` reste prioritaire et inchangé.
- Fichiers de départ : `tools/verify_fuel_menu.gd` (~26-157), `tools/verify_imola_stage.gd` (~15-42), `tools/verify_wiper.gd` (~23-36), `tools/verify_stage_replay.gd` (~45-76), `tools/verify.ps1` (liste des tâches ~329-367), `src/RacingGame.Client/Assembly/SessionSetup.cs`.
- Exécuter chaque script migré une fois (une instance de Godot à la fois) ; un script déjà rouge avant migration (`git stash`) est signalé, pas corrigé.
- Scénarios d'itération : aucun headless ; `RG_ONLY=frontière|architecture` en fin de prompt.
- Critère de sortie : plus aucune occurrence de `VehicleSelectionMenu` dans `tools/` ni `src/` ; scripts migrés verts.
