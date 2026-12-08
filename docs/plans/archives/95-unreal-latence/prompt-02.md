# Prompt 02 — Journal de mesure RG_PERF

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-module.md](contrat-module.md), [contrat-mesure.md](contrat-mesure.md).

- Objectif : mesurer en conduite cadence, GPU, résolution et latence, avant de rien changer.
- Ajouter à `RacingPerf` : `void Sample(float DeltaSeconds);`, appelée à chaque image depuis `ARacingHud::DrawHUD` (`RacingHud.cpp`).
- Fichiers de départ : `RacingPerf.*`, `RacingHud.cpp` (`DrawHUD`), `RacingCapture.cpp` ~380-390. Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : aucun.
- Critère de sortie : `./tools/unreal/build.ps1` en code 0 (garde-fou de frontière compris).
