# Prompt 10 — Godot, lot 1 : racine, rejeu, contrôles, caméra

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-interfaces.md](contrat-interfaces.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : rebrancher sur le contrat les fichiers de `src/clients/RacingGame.Client.Godot` : `RacingGameRoot.cs`, `RacingGameRoot.Presentation.cs`, `Gameplay/` (13 fichiers : `ReplayController`, `ReplayLauncher`, `ChaseCamera*`, `WakeField`, HUD, bandeau de pause), `Controls/` (`ControlsHost`, `ControlsSimulation`). Types : `GameHost` devient `IGameSession`, `HostBuffers` `IHostBuffers`, `HostCommands` `IHostCommands`, `HostEvents` `IHostEvents`, `HostReplays` `IHostReplays`, `HostSimulatedControls` `IHostSimulatedControls` ; `ReplayPlayback.Info` reste une donnée.
- Création : écrire `Assembly/HostComposerLoader.cs` (chargeur du prompt 09, une quinzaine de lignes, aucun `RacingGame.Composition` en jeton de type : le nom est une chaîne de configuration) et un détenteur statique `Assembly/ClientHost.cs` (`IHostServices Services`) posé au démarrage ; `RacingGameRoot` construit `HostLaunch` et `SessionStart`, appelle `Services.CreateSession`. Plus d'appel à `GameHost.Create` dans ce lot.
- `HostBuffers.DescribeFfbStatus` : remplacer par `IHostBuffers.FfbStatus`.
- Le csproj n'est pas modifié (prompt 13) : le compilateur ne prouve pas encore l'absence d'accès. Contrôle de lot : script jetable qui liste, dans ces dossiers, les identifiants de types de l'hôte hors contrat (colonne `Devenir` = `H` ou classe concrète de `contrat-inventaire.md`) ; attendu 0. Les noms de méthodes publiques appelées par `tools/godot/verify_*.gd` restent identiques (grep avant et après).
- Comportement : aucune valeur, aucun ordre d'appel, aucun seuil changé ; un appel d'interface par image au plus par rôle.
- Aucun test Godot. Build : `dotnet build src/clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj -c Debug --nologo -v q`.
- Scénarios d'itération : `RG_ONLY=frontière : accès directs|frontière : champs consommés|frontière : client factice|contrat d'hôte : jetons|architecture`.
- Critère de sortie : build 0 erreur ; scénarios verts ; contrôle de lot à 0 ; liste des fichiers rebranchés au compte rendu ; commit.
