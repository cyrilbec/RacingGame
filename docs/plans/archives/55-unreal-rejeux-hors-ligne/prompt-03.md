# Prompt 03 — Caméras de rejeu

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-rejeu.md](contrat-rejeu.md) (« Caméras de rejeu »).

- Objectif et périmètre : `URacingReplayCameras` (poursuite, embarquée, TV, plan de caméra), fonctions pures de pose testées (`RacingGame.Replay.Cameras` : poste TV à la station 0 et 250 m d'Imola, valeurs écrites d'abord à partir des formules et de `rg_host_road_frame`). — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCapture.cpp` (`ComputePose`, modèle), `RacingHostSubsystem.h` (`RoadFrame`), `RacingCarPawn.cpp` (caméra).
- Scénarios d'itération : `build.ps1`, `test.ps1` ; lancement d'un rejeu en `-game` avec `-rgreplaycams=1`.
- Critère de sortie : test vert ; essai listé (rejeu regardé : changements de caméra, voiture cadrée).
