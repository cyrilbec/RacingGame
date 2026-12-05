# Prompt 05 — Coût et préréglages

Modèle : Haiku, thinking low.

Contrats à lire : [contrat-sols.md](contrat-sols.md).

- Objectif et périmètre : relevé de `gpu_ms` à Sebring pour les quatre préréglages ; si le feuillage Nanite dépasse de plus de 30 % le coût du prompt 03 en Haut, distance d'élimination des arbres par préréglage (`InstanceEndCullDistance` : Bas 600 m, Moyen 1 200 m, Haut et Ultra illimitée).
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp`, acteurs `ARacingGrass`, `RgVegetation`.
- Scénarios d'itération : `build.ps1`, `capture-track-render.ps1 -Tag p05-<préréglage> -Stage sebring -Quality <préréglage>`.
- Critère de sortie : quatre planches, `gpu_ms` dans les Acquis.
