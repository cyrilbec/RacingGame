# Prompt 07 — Scripts de vérification Godot

Modèle : Haiku, thinking medium

- Objectif et périmètre : migrer chaque script `tools/*.gd` qui instancie `VehicleSelectionMenu.tscn` (liste dans « Acquis » du prompt 01) vers `StartMenu.tscn` et son API ; mêmes véhicule, spéciale et conditions qu'avant. Puis supprimer `VehicleSelectionMenu.cs` et `.tscn`.
  - Correspondances : `%Vehicles` → `SetOption("session.vehicle", id)` ; `%Stages` → `session.stage` ; `%StartButton` → `StartSession()` ; carburant → `session.fuel` (litres) ; météo → `weather.*` ; gomme → `session.rubber`. Une assertion qui lisait un nœud du menu appelle `GetOptionValue(id)`.
- Fichiers de départ : `tools/verify_fuel_menu.gd` (~26, ~125), `tools/verify_imola_stage.gd` (~15-42), `tools/verify_wiper.gd` (~23-36), `src/RacingGame.Client/StartMenu.cs`.
- Exécuter chaque script migré une fois avec la console Godot (une instance à la fois) ; un script déjà rouge avant migration (`git stash`) est signalé, pas corrigé.
- Scénarios d'itération : aucun headless ; fin de prompt : headless complet.
- Critère de sortie : plus aucune occurrence de `VehicleSelectionMenu` dans `tools/` ni `src/` ; scripts migrés verts.
