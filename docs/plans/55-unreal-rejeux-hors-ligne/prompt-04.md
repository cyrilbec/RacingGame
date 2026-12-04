# Prompt 04 — Rendu image par image

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-rejeu.md](contrat-rejeu.md) (« Tâche de rendu »).

- Objectif et périmètre : `ARacingReplayRenderer` et `-rgreplayrender=`, modes `cinema` et `pathtracer`, `r.PathTracing=True` dans `DefaultEngine.ini`, liste des réglages Lumen poussés consignée.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingCapture.h/.cpp` (directeur de capture, modèle), `RacingGameMode.cpp` (`StartPlay`), `RacingRenderQuality.cpp`, `Config/DefaultEngine.ini`.
- Scénarios d'itération : `build.ps1`, `test.ps1` ; rendu de 2 s d'un rejeu en 1280×720 dans chaque mode, deux fois en `cinema`.
- Critère de sortie : 120 images par mode ; les deux rendus `cinema` ont les mêmes poses de voiture (journal `RG_REPLAY pose` comparé) ; contrôle à l'œil d'une image de chaque mode.
