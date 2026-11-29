# Prompt 13 — Entrées : actions, événements, fenêtre

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-entrees.md](contrat-entrees.md).

- Objectif et périmètre : `HostCommands` et `HostEvents` remplacent les appels directs de `GameHost` par le client ; `GameHost` n'expose plus `Presented`, `Camera`, `Replay`, `Anchors`, `SendAction`, `TryDequeueAction`, `Notice`, `CockpitMessage` (passés `internal`).
  - Tests d'abord : « frontière : équivalence entrées actions » : une séquence d'appels (`Send(HostAction)`, `SetFreeCamera`, `SetViewer`, `SetAnchors`, `Replay(...)`, `SetTimeScale`) produit le même état d'hôte que les appels directs ; `TryDequeueEvent` restitue dans l'ordre les actions, avis et messages de cockpit produits par une séquence scriptée ; 0 octet alloué par appel.
  - Jumelles de DTO : `FreeCameraCommand` (de `FreeCameraInput`), `ViewerCommand` (de `ViewerPose`), `AnchorsCommand` (de `CameraAnchors`), `ReplayCommand`, `HostAction` (déjà dans `RacingGame.Host`), `HostEvent` ; comparées aux originaux par réflexion.
  - Migrer `RacingGameRoot.cs` (~195-296 : `Notice`, `CockpitMessage`, `TryDequeueAction`, `SendAction`, `SetFreeCameraInput`, `SetViewerPose`, `Anchors`), `ReplayController.cs` (~127-151 : `Replay`, `SendAction`, `TimeScale`), `ChaseCamera.cs` (écritures restantes du prompt 12).
  - Relever pour le prompt 14 la liste complète des membres de `ControlsService`, `VehicleUserSettings` et des magasins de réglages appelés par `VehicleSelectionMenu.cs`, `WeatherMenuSettings.cs`, `LegacySettingsImporter.cs`, `ChaseCamera.Free.cs`, `RacingGameRoot.cs` (hors écrans de commandes et FFB, plan 23) ; l'inscrire dans la ligne « Acquis » du prompt (noms exacts, un fichier par ligne).
- Fichiers de départ : `src/RacingGame.Client/RacingGameRoot.cs`, `Gameplay/ReplayController.cs`, `Gameplay/ChaseCamera.cs`, `src/RacingGame.Host/GameHost.cs` (~105-180), `GameHost.Tick.cs` (~38-51), `HostAction.cs`.
- Cliquet : retirer les lignes des fichiers migrés ; `RacingGameRoot.cs` garde ses lignes `Session`, `Frontend` jusqu'au prompt 14 et ses lignes `Controls`, `Audio` jusqu'au plan 23.
- Scénarios d'itération : `RG_ONLY=frontière|host` ; fin de prompt : headless complet, build client.
- Critère de sortie : scénarios verts, empreinte inchangée, aucun verrou ajouté, liste des membres de réglages inscrite.
