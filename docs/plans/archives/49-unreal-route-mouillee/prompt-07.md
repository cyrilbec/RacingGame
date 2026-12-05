# Prompt 07 — Pluie vivante : anneaux, impacts, ruissellement

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-pluie.md](contrat-pluie.md) (sections 1 à 3, « Normale et opacité », « Qualité »), [contrat-route.md](contrat-route.md) (paramètres).

- Objectif et périmètre : `RgRipples`, `RgImpacts`, `RgRunoff` dans `RgRoad.ush` ; `M_RgRoadNormal` avec son opacité `On` ; `RippleQuality` et `Effects` posés par `RacingRender::ApplyQuality` ; miroir `RacingRoad::RunoffDirection` et test `RacingGame.Road.Runoff`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Shaders/RgRoad.ush` (prompt 06), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRenderQuality.cpp` (`ApplyQuality`), `RacingRoadSurface.cpp`, `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build.ps1`, `test.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p07-<préréglage> -State mouille -Quality <Moyen|Haut|Ultra>`.
- Critère de sortie : test vert ; contrôle à l'œil sur `rasant` (Haut) : anneaux dans les flaques, aspect du film moins uniforme ; `gpu_ms` relevé pour Moyen, Haut et Ultra, puis reporté dans les Acquis.
