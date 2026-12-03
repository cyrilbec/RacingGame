# Prompt 08 — Lien et pause dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-lien.md](contrat-lien.md).

- Objectif et périmètre : `WindowFocus` (`Controls.DirectInput`, `LibraryImport` de `user32.dll`, logique d'`IsForeground` reprise de `WindowsWheelPlatform` ~19 et partagée), `HostWindow`, `LauncherLink`, `GameLink` interne, pause de `GameHost` (`PauseState`, `QuitRequested`, Échap, Maj+Échap, `FfbSettings`, `resume`, `restart`, `quit`, rupture) et champ `FrameView.PauseState` (procédure « Ajouter un champ à FrameView » du README de `Host`, `rg_frame_view.h` régénéré par `--write-native-header`).
  - Échap arrive encore par `ControlsService.NotifyKeyPress` (clavier transmis par le moteur jusqu'au prompt 09) : la pause l'intercepte avant les liaisons, dans une méthode interne `GameHost.HandleEscape(bool shift)` que le prompt 09 réutilise.
  - Client Godot, seulement : `QuitRequested` → `GetTree().Quit()` ; `RacingGameRoot._UnhandledKeyInput` (~227) n'ouvre plus `ControlsScreen` sur Échap quand l'hôte a consommé la touche ; bandeau de pause du HUD (`MinimalHud`) en `PausedStandalone`.
  - Résultat attendu : Godot lancé seul, Échap met en pause (volant sans couple), Échap reprend, Maj+Échap quitte.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs`, `GameHost.Commands.cs`, `HostEvents.cs` (~38), `FrameView.cs`, `src/RacingGame.Session/RealtimePhysicsLoop.cs` (`SetPaused` ~127), `src/RacingGame.Controls/ForceFeedbackRuntime.cs` (~146, `StopForce`), `src/RacingGame.Controls.DirectInput/WindowsWheelPlatform.cs` (~19-27), `src/RacingGame.Client/RacingGameRoot.cs` (~227-242), `Gameplay/MinimalHud.cs`.
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=lien|natif : en-tête|frontière : champs|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : « lien : » verts, en-tête à jour, champ consommé par le client ; essai Godot autonome décrit dans le compte rendu.
