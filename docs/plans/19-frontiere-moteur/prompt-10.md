# Prompt 10 — GameHost : composition et cycle de vie

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-gamehost.md](contrat-gamehost.md), [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : implémenter `HostOptions`, `HostAction` et `GameHost` dans `src/RacingGame.Host/`, avec les compléments de l'inventaire. Ce prompt ne modifie pas le client Godot (prompt 11) : le code de `RacingGameRoot`/`ControlsHost` est reproduit, pas déplacé.
  - `Create` : catalogues Frontend sur `options.Content`, puis `VehicleSpecs` et `StageSetup`.
  - `Start` : la séquence de composition numérotée de l'inventaire, dans le même ordre.
  - `Tick` : `TryReadLatest`, `VehiclePresentationInterpolator`, `CameraRig.Update`, `FrameViewBuilder.Fill`, copie des traces et des instantanés gomme/eau dans `HostBuffers`.
  - `Dispose` : la séquence d'arrêt de l'inventaire.
- Fichiers de départ : `src/RacingGame.Session/Hosting/SessionComposer.cs` (`Compose` ~22) ; `src/RacingGame.Session/RealtimePhysicsLoop.cs` ; `src/RacingGame.Client/RacingGameRoot.cs` (`_Ready` ~107, `_Process` ~270, `_ExitTree` ~236), en lecture seule ; les types Frontend des prompts 04 à 09 (voir « Acquis »).
- Fichiers sous 500 lignes : découper en `GameHost.cs`, `GameHost.Compose.cs`, `GameHost.Tick.cs`.
- Tests d'abord : scénario « host : gamehost » (`src/RacingGame.Physics.Headless/GameHostScenarios.cs`). Il construit `GameHost` avec `DirectoryContentStore(<src>/RacingGame.Client)`, `NullAudioBackend`, `WindowHandle = 0`, sans backend de commande, un `DriverOverride` scripté (gaz 0,5 pendant 2 s) et le préréglage Unreal. Il vérifie :
  - `Start`, puis 120 `Tick` de 1/60 s espacés en temps réel : `Tick` croissant, `Body.Position` qui avance en +X Unreal, `Version == 1` ;
  - 0 octet par `Tick` après 10 de chauffe ;
  - `Dispose` arrête les threads (aucun thread de boucle vivant après `Dispose`) ;
  - même voiture, même spéciale et mêmes commandes indexées par pas, composées par `SessionComposer` directement : publications brutes identiques au bit sur les 500 premiers pas (comparaison par pas, sans temps réel : utiliser le pas manuel de la session s'il existe, sinon le signaler).
- Ne pas modifier `fingerprints/solver.json` ; pas de `--update-fingerprints`.
- Scénarios d'itération : `RG_ONLY=host : gamehost|empreinte` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert, aucun verrou ajouté (grep `lock (` dans `src/RacingGame.Host` : 0).
