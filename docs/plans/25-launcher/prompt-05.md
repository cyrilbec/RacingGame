# Prompt 05 — Requête de session, verrou et lancement

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : implémenter `SessionRequest` (JSON par un contexte source-generated de Host, `AtomicJsonFile`), `UserDataLock` (pris par `OptionCatalog.Open(…, owner: true)`), `EngineLaunch`, `OptionCatalog.BuildRequest` (dont `Opponents` depuis `session.opponents` et `session.opponentVehicle`) et l'écriture de `session-request.json`. Client : `--session <chemin>` lu par `SessionRequest.TryFromCommandLine(OS.GetCmdlineUserArgs())` ; présent, la scène de départ crée l'hôte depuis la requête (`ApplyTo`) et entre dans la spéciale sans menu.
  - Résultat attendu : `<console Godot> --path src/RacingGame.Client -- --session x.json` démarre directement la spéciale demandée ; sans l'argument, comportement actuel.
  - Comportements touchés : démarrage (`RacingGameRoot.EnterWithPackages`) ; `--replay` reste prioritaire et inchangé ; `--opponents`, s'il est donné, remplace `Opponents` de la requête (`ReadOpponentIds` ~273).
- Fichiers de départ : `src/RacingGame.Host/HostOptions.cs`, `src/RacingGame.Client/Gameplay/ReplayLauncher.cs` (~20-31, modèle d'argument), `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` (~79, `StartStage` ~304), `src/RacingGame.Client/RacingGameRoot.cs` (`EnterWithPackages` ~56, `Prepare` ~69-90, `ReadOpponentIds` ~273).
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options|frontière` ; fin de prompt : headless complet, build du client.
- Critère de sortie : tous les « options : » verts ; commande d'essai manuel donnée dans le compte rendu.
