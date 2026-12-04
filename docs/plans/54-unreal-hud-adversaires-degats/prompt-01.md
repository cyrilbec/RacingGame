# Prompt 01 — HUD

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) (« HUD »).

- Objectif et périmètre : portage de `MinimalHud.cs` dans `ARacingHud`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs`, `MinimalHud.Fault.cs` (références), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHud.h/.cpp`, `src/RacingGame.Host.Native/include/rg_frame_view.h`.
- Scénarios d'itération : `build.ps1`, `test.ps1` ; lancement `-game` sur Imola pour une capture d'écran du HUD (`HighResShot` par `-ExecCmds`).
- Critère de sortie : contrôle à l'œil de la capture : tous les éléments de `MinimalHud.cs` présents et lisibles en 1 080 p.
