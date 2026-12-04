# Prompt 06 — FOV capot réglable et mémorisé

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-camera-capot.md](contrat-camera-capot.md).

- Objectif : les actions de champ de vision agissent aussi en vue capot ; la valeur est gardée par véhicule, comme le FOV intérieur.
- Fichiers de départ :
  - hôte : `src/RacingGame.Host/HostCommands.cs` (~l.26), `src/RacingGame.Host/GameHost.Commands.cs` (~l.39) ;
  - client : `src/RacingGame.Client/Gameplay/ChaseCamera.cs` (~l.24-26) ;
  - réglages : `VehicleSettings.cs` (~l.31-33, ~l.87-89), `VehicleSettingsSession.cs` (~l.107-119) et `VehicleSettingsStore.cs` ;
  - écran des contrôles : `ControlsUi/ControlsScreen.cs` (SpinBox `InteriorFov` ~l.254-257, ~l.367) : ajouter `HoodFov` sur le même modèle ;
  - doc : `src/RacingGame.Client/controls.md` (~l.28, ~l.76).
- Modèle à suivre : `InteriorFov` de bout en bout. `vehicle-settings.json` sans `hoodFovDegrees` = défaut du manifeste (pas de migration).
- Scénarios :
  - `VehicleSettingsScenarios.cs` (~l.46-54) : bornes et null ;
  - `FrontiereEntreesScenarios.cs` (~l.159) : aller-retour de `HoodFov` sur le modèle de « FOV intérieur » ;
  - `FrontiereReglagesScenarios.cs` (~l.183-220) : réglage gardé après changement de vue.
- Pas de test pendant le développement : ne lancer ni build, ni RG_ONLY, ni verify-quick, ni Godot. Le code est écrit par lecture du contrat ; l'utilisateur teste en fin de plan (prompt 10).
- Critère de sortie : scénarios verts ; un FOV capot réglé survit à un redémarrage (scénario de stockage).
