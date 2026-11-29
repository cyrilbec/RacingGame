# Prompt 11 — Client Godot sur GameHost : composition et image

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-gamehost.md](contrat-gamehost.md), [contrat-frameview.md](contrat-frameview.md).

- Objectif et périmètre : `RacingGameRoot` crée un `GameHost` à la place de sa composition.
  - `HostOptions` : `GodotContentStore`, `ProjectSettings.GlobalizePath("user://")`, `EngineAxes.Godot`, fabriques `FmodCoreAudioBackend`/`NullAudioBackend` et backends DirectInput, `DriverCommandSource` existant comme `DriverOverride`, rejeu.
  - `_Process` appelle `Tick` et applique `FrameView`/`HostBuffers` aux nœuds. La caisse, les roues et la caméra lisent `FrameView` ; traces, gomme et eau lisent `HostBuffers`.
  - `_ExitTree` appelle `Dispose`.
  - Ce qui lit encore `VehiclePresentation` directement (extensions `IVehicleVisualExtension`, tableau de bord, déformation des pneus) peut continuer via un accesseur de `GameHost` prévu par l'inventaire. Ne pas tout faire passer par `FrameView` dans ce prompt.
- Fichiers de départ : `src/RacingGame.Client/RacingGameRoot.cs` (membres listés dans l'inventaire), `PhysicsRunner` (supprimé si l'inventaire le classe Host), `src/RacingGame.Client/Gameplay/ChaseCamera.cs`.
- Hors de ce prompt : `ControlsHost` (prompt 12). S'il faut un raccord temporaire, l'écrire minimal et le signaler dans le compte rendu.
- Comportement à conserver : ordre de chargement, sortie du jeu sur exception de chargement (scène à moitié construite libérée), rejeu par `--replay` et menu, `TimeScale`.
- Ne pas modifier les scénarios « host : gamehost » ni « host : frameview » ; un échec = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=host|architecture` ; fin de prompt : headless complet.
- Critère de sortie : plus de `SessionComposer`, `RealtimePhysicsLoop.Start` ni `AudioRuntime` construit dans `src/RacingGame.Client` (grep) ; `RacingGameRoot.cs` sous 350 lignes. — essai en jeu au prompt 16.
