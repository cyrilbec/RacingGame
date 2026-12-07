# Prompt 06 — Interfaces, lot B : commandes, entrées, contrôles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : ajouter `IHostCommands` (reprend chaque méthode de `HostCommands` : `Send`, `Replay`, `SetFreeCamera`, `SetViewer`, `SetAnchors`, `SetBodyBounds`, `SetWindscreen`, `SetTimeScale`, `SetTelemetryVisible`, `SetFocused`, `NotifyKey`, `FreeCameraDragging`, `CameraState`, `PresentFree`, `GroundHeight`), `IHostSimulatedControls` (surface de `HostSimulatedControls` appelée par `ControlsSimulation.cs` et `RacingGameRoot.cs`) et `IHostControls` (surface de `HostControls` appelée par `Controls/ControlsHost.cs`, d'après l'inventaire) ; `HostCommands`, `HostSimulatedControls` et `HostControls` les implémentent. `IGameSession.Commands` renvoie `IHostCommands`.
- Structures de commande passées par `in` (déjà le cas) ; aucun paramètre `Func` ni délégué. `SetBodyBounds(Vector3, Vector3)` et les types `System.Numerics` restent tels quels.
- Les profils, la capture et la calibration (utilisés par le launcher) ne sont pas exposés ici : seulement ce que Godot ou l'adaptateur appellent (inventaire).
- Aucun client rebranché. Aucun scénario ni seuil modifié.
- Fichiers de départ : `src/RacingGame.Host/HostCommands.cs` (~58-124), `HostInput.cs`, `Controls/HostControls.cs`, `GameHost.Commands.cs`, `GameHost.ClientRelay.cs`.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : interfaces|entrées|pause|frontière : surface|contrôles|architecture`.
- Critère de sortie : « interfaces » ne signale plus que les lots 07 et 08 ; scénarios d'entrées et de pause verts ; commit.
