# Prompt 09 — Touches du rejeu et de la caméra libre dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : section « Rejeu et caméra libre » du contrat : `GameHost.NotifyPointer`, `InputRouter` (interne) appelé par `GameHost.NotifyKeyPress`, `NotifyPointer` et `Tick` (touches tenues lues par `HostOptions.IsKeyDown`), qui produit les mêmes `ReplayCommandKind` et `FreeCameraCommand` que le client aujourd'hui.
  - Reprendre à l'identique les gains, sensibilités et conditions de `ChaseCamera.Free.cs` (~58-113) : vol, regard, panoramique, zoom, champ de vision, vitesse de vol.
  - Client Godot : `ControlsHost._Input` transmet aussi la souris (`NotifyPointer`) ; `ReplayController.cs` (~116-128) et `ChaseCamera.Free.cs` ne lisent plus ni touche ni souris ; bandeau du rejeu corrigé (« Retour arrière : début »).
  - `HostCommands.SetFreeCamera` et `HostCommands.Replay` : internes si plus aucun client ni script ne les appelle ; sinon laissés publics et signalés.
  - Résultat attendu : rejeu et caméra libre se commandent comme avant, sans une ligne de décision de touche dans le client.
  - Aucune allocation par `Tick` ni par événement de souris.
- Fichiers de départ : `src/RacingGame.Host/InputRouter.cs` (à créer), `GameHost.cs` (~239-252), `GameHost.Commands.cs` (~19-62), `HostCommands.cs` (~9, ~36-37, ~67-77), `src/RacingGame.Frontend/Camera/CameraRig.cs` (~275-356), `src/RacingGame.Client/Gameplay/ChaseCamera.cs` (~42), `ChaseCamera.Free.cs`, `ReplayController.cs` (~57-142), `Controls/ControlsHost.cs` (~91-95), `tools/verify_free_camera.gd` (~139-145), `tools/verify_stage_replay.gd` (~256-259).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=frontière|rejeu|pause|architecture` ; fin de prompt : mêmes scénarios, build du client, `tools/verify_free_camera.gd` et `tools/verify_stage_replay.gd` une fois chacun.
- Critère de sortie : « frontière : rejeu » et « frontière : caméra libre » verts ; les deux scripts verts.
