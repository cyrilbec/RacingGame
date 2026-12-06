# Prompt 04 — Caméras de rejeu, capot et arrière par l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-bascule.md](contrat-bascule.md).

- Objectif : `-rgreplaycams=1` remplit `rg_host_options.replay_cameras` ; `URacingReplayCameras` ne fait plus qu'appliquer `view.camera` (pose, champ, `replay_shot`) ; `ARacingCarPawn` envoie sa boîte de carrosserie par `rg_host_set_body_bounds` avant `rg_host_start` et supprime ses positions capot et arrière fixes. Le rendu hors ligne (`ARacingReplayRenderer`, liste `cameras` de la tâche) force le plan par l'hôte s'il le permet, sinon garde sa liste comme surcharge d'outil.
- Fichiers de départ : `RacingReplayCameras.cpp` et `.h`, `Tests/` « RacingGame.Replay.Cameras » (retiré : remplacé par « frontière : équivalence caméras » de l'hôte), `RacingReplayRenderer.cpp` (81-115), `RacingCarPawn.cpp` (686-701), `RacingHostSubsystem.cpp` (création des options, appel de `rg_host_start`), `RacingHostApi.h` et `.cpp`.
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1` ; `RG_ONLY=frontière : équivalence caméras|natif :` côté hôte.
- Critère de sortie : build, tests et scénarios verts ; aucune logique de choix de plan ni de lissage de cap dans le client. Essai en jeu à lister : vue capot et arrière comme Godot, rejeu avec `-rgreplaycams=1`.
