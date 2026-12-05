# Prompt 01 — Vues de capture du cockpit

Modèle : Haiku, thinking medium.

Contrats à lire : [contrat-habitacle.md](contrat-habitacle.md) (« Vues de capture »).

- Objectif et périmètre : vues `cockpit` et `retro`, option `"cockpit": true` du directeur de capture.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCapture.h/.cpp` (`ComputePose`, lecture des vues), `RacingCarPawn.cpp` (caméra pilote), `tools/unreal/capture_car_views.json`.
- Scénarios d'itération : `build.ps1`, `test.ps1`, `capture-track-render.ps1 -Tag p01 -Views car -State sec`.
- Critère de sortie : contrôle à l'œil : `cockpit` montre le volant, le tableau de bord et la piste ; `retro` cadre le rétroviseur central.
