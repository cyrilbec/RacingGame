# Prompt 21 — Godot réduit à l'image

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-controles.md](contrat-controles.md), [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : préalable : porte d'essai du prompt 20 passée. Supprimer du client Godot `ControlsUi/` (et son `README.md`), la partie réglages de `ForceFeedbackPanel` (ce qui reste, graphes et statut, est renommé `FfbTelemetryHud`), l'ouverture provisoire par F1 et `RacingGameRoot.OpenControls` ; `Controls/ControlsSimulation.cs` devient un relais vers `GameHost.SimulatedControls` ; `Controls/ControlsHost.cs` ne garde que la transmission (fenêtre, touches, souris, focus).
  - Hôte : `ControlsService`, `ControlsServiceOptions`, `HostOptions.Controls`, `GameHost.Controls` deviennent `internal` ; `HostAction.BeginEditing`/`EndEditing` ne sont plus émis par aucun client ; exception `Plan23` supprimée de `FrontiereSurfaceScenarios.cs` (~9, ~14, ~22).
  - Frontière : `frontiere-acces.txt` vidé puis supprimé, sa lecture retirée de `FrontiereScenarios` ; `ExpectedReferences` (~13-17) = `RacingGame.Host` seul ; `RacingGame.Client.csproj` ne référence que `RacingGame.Host`.
  - Scripts : `verify_tires_ui.gd` et les parties d'écran de `verify_controls_simulator.gd` supprimés (contrôles dans « contrôles : ») ; ce dernier ne garde que la conduite par périphériques simulés en partie (supprimé s'il ne reste rien) ; `verify.ps1` (~329-367) mis à jour.
  - `controls.md` du client : contenu utile déplacé vers `src/RacingGame.Launcher/README.md` (créé s'il manque), puis supprimé.
- Fichiers de départ : `src/RacingGame.Client/ControlsUi/`, `Gameplay/ForceFeedbackPanel.cs`, `Controls/ControlsHost.cs`, `Controls/ControlsSimulation.cs`, `RacingGameRoot.cs` (~204, ~232-246, ~363-364), `RacingGame.Client.csproj`, `src/RacingGame.Host/ControlsService.cs`, `HostOptions.cs`, `GameHost.cs`, `src/RacingGame.Physics.Headless/FrontiereScenarios.cs`, `FrontiereSurfaceScenarios.cs`, `frontiere-acces.txt`, `tools/verify.ps1`.
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=frontière|architecture|contrôles|pause` ; fin de prompt : headless complet (`AGENTS.md`), build du client, `verify_imola_stage.gd` une fois.
- Critère de sortie : client Godot sans aucun écran de réglage ni référence hors `RacingGame.Host` ; headless complet vert.
