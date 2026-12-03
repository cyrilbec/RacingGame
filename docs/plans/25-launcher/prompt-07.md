# Prompt 07 — Scripts de vérification Godot

Modèle : Haiku, thinking medium

- Objectif et périmètre : migrer les 15 scripts `tools/verify_*.gd` qui instancient `VehicleSelectionMenu.tscn` (nœuds dans « Acquis » du prompt 01) vers `StartMenu.tscn` et son API ; mêmes véhicule, spéciale et conditions qu'avant. Scripts : `verify_tires_ui`, `verify_wiper`, `verify_tire_deformation`, `verify_tire_emissions`, `verify_stage_replay`, `verify_rain_render`, `verify_free_camera`, `verify_fuel_menu`, `verify_imola_stage`, `verify_dashboard_display`, `verify_dashboard_leds`, `verify_ffb_ui`, `verify_center_mirror`, `verify_controls_simulator`, `verify_controls_ui`. Les autres scripts et la suppression du menu : prompt 17.
  - Correspondances : `%Vehicles` → `SetOption("session.vehicle", id)` ; `%Stages` → `session.stage` ; `%StartButton` → `StartSession()` ; carburant → `session.fuel` (litres) ; météo → `weather.*` ; gomme → `session.rubber` ; `%RenderQuality` → `render.quality`. Une assertion qui lisait un nœud du menu appelle `GetOptionValue(id)`.
- Fichiers de départ : `tools/verify_fuel_menu.gd` (~26, ~125), `tools/verify_imola_stage.gd` (~15-42), `tools/verify_wiper.gd` (~23-36), `src/RacingGame.Client/StartMenu.cs`.
- Exécuter chaque script migré une fois avec la console Godot (une instance à la fois) ; un script déjà rouge avant migration (`git stash`) est signalé, pas corrigé.
- Scénarios d'itération : aucun headless ; `RG_ONLY=architecture` en fin de prompt.
- Critère de sortie : plus aucune occurrence de `VehicleSelectionMenu` dans `tools/verify_*.gd` ; scripts migrés verts.
