# Prompt 20 — Godot réduit à l'image

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md).

- Objectif et périmètre : supprimer du client Godot `ControlsUi/` (et son `README.md`), la partie réglages de `ForceFeedbackPanel` (le graphe de télémétrie reste un élément du HUD), l'ouverture provisoire par F1 et `Controls/ControlsSimulation.cs` (le simulateur devient `HostOptions.SimulatedControls`, argument `--controls-simulator` conservé et lu par le client) ; `ControlsHost.cs` ne garde que la remise de la fenêtre.
  - Hôte : `ControlsService` et `ControlsServiceOptions` `internal` ; exception `Plan23` supprimée de `FrontiereSurfaceScenarios.cs` (~9, ~14, ~22).
  - Frontière : `frontiere-acces.txt` vidé puis supprimé, sa lecture retirée de `FrontiereScenarios` (règle stricte pour tous les jetons) ; `ExpectedReferences` (~13-17) = `RacingGame.Host` seul ; `RacingGame.Client.csproj` ne référence que `RacingGame.Host`.
  - Scripts : `verify_controls_ui.gd`, `verify_ffb_ui.gd`, `verify_tires_ui.gd` supprimés (leurs contrôles sont dans « contrôles : ») et retirés de `verify.ps1` (~329-332) ; `verify_controls_simulator.gd` adapté à `SimulatedControls`.
  - `controls.md` du client : contenu utile déplacé vers `src/RacingGame.Launcher/README.md` (créé s'il manque), puis supprimé.
- Fichiers de départ : `src/RacingGame.Client/ControlsUi/`, `Gameplay/ForceFeedbackPanel.cs`, `Controls/ControlsHost.cs`, `Controls/ControlsSimulation.cs`, `RacingGameRoot.cs`, `RacingGame.Client.csproj`, `src/RacingGame.Host/ControlsService.cs`, `HostOptions.cs`, `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `FrontiereSurfaceScenarios.cs`, `tools/verify.ps1`.
- Scénarios d'itération : `RG_ONLY=frontière|architecture|contrôles|entrées` ; fin de prompt : headless complet (`AGENTS.md`), build du client, `verify_controls_simulator.gd`.
- Critère de sortie : client Godot sans aucun écran de réglage ; essai en jeu : partie lancée du launcher, HUD et télémétrie FFB affichés, Échap → launcher.
