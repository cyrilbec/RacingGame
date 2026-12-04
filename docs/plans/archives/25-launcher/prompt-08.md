# Prompt 08 — Pause autonome et reprise en deux temps

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-frontiere.md](contrat-frontiere.md).

- Objectif et périmètre : section « Pause » du contrat.
  - `PauseArbiter` : seul appelant de `RealtimePhysicsLoop.SetPaused` ; `ControlsService.BeginEditing`/`EndEditing` (~262, ~277) et `ReplayDirector.Present` (~85) lèvent et baissent leur raison au lieu d'appeler la boucle (condition `_isEditing` de `ReplayDirector` devenue inutile).
  - Échap et Maj+Échap dans `GameHost.NotifyKeyPress`, avant `ControlsService` ; `GameHost.PauseState`, `ResumeCountdown`, décompte avancé par `Tick`, `HostEventKind.QuitRequested`.
  - `FrameView.PauseState` et `ResumeCountdown` (procédure « Ajouter un champ à FrameView », `rg_frame_view.h` régénéré par `--write-native-header`).
  - Client Godot : `QuitRequested` → `GetTree().Quit()` ; bandeau de pause et de décompte dans `MinimalHud` (textes du contrat) ; `RacingGameRoot._UnhandledKeyInput` (~232-240) : F1 ouvre `ControlsScreen` (provisoire), Échap n'y est plus traité.
  - Résultat attendu : Godot lancé, Échap met en pause (volant sans couple, son coupé), Échap lance le décompte de 3 s puis la course reprend avec un couple qui remonte, Maj+Échap quitte ; en rejeu, Espace et Échap mettent tous deux en pause sans s'annuler.
  - Comportements touchés : pause de l'écran des commandes, pause et fin du rejeu, `--replay` démarré en pause (`ReplayStartsPaused`).
- Fichiers de départ : `src/RacingGame.Host/PauseArbiter.cs` (surface du prompt 02), `GameHost.cs` (~237-252), `GameHost.Tick.cs` (~80-83, ~219), `GameHost.Compose.cs` (~132-154), `ReplayDirector.cs` (~47-93), `ControlsService.cs` (~254-280), `HostEvents.cs` (~38-79), `FrameView.cs`, `FrameViewBuilder.cs`, `src/RacingGame.Session/RealtimePhysicsLoop.cs` (~127-159), `src/RacingGame.Client/RacingGameRoot.cs` (~232-246, ~353-364), `Gameplay/MinimalHud.cs` (~42-69), `MinimalHud.Fault.cs`.
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=pause|rejeu|natif : en-tête|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client, `tools/verify_stage_replay.gd` une fois.
- Critère de sortie : « pause : » verts, en-tête à jour, champs consommés par le client ; commandes de l'essai Godot dans le compte rendu.
