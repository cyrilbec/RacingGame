# Prompt 04 — Unreal : matériaux scannés du sol

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sol.md](contrat-sol.md), [contrat-polyhaven.md](contrat-polyhaven.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : `UnrealScannedSurfaces` selon le contrat du sol (jumeaux `_Scan`, anti-répétition, couleur moyenne ramenée à l'origine).
- Fichiers de départ : `tools/unreal/rg_ground_materials.py` (`build_ground_simple` ~400, `build_multilayer` ~191, `GROUND_TINT_HLSL` ~364 : paramètres `ScanBlend` et textures du scan, branche désactivée à `ScanBlend` 0 sans coût d'échantillonnage) ; `tools/unreal/rg_ground_import.py` (`reparent_stage_materials` ~222, `fill_imported` ~190 : création des jumeaux, rapport des moyennes de couleur) ; client `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingRoadSurface.cpp` (~83-107 : choix du parent) ; nouveau `RacingGroundLook.h`/`.cpp` (`ApplyGroundLook(int32 Setting, int32 Value)`, mémorise le choix lu par `RacingRoadSurface`) ; `RacingRenderSettings.cpp` (`case` d'une ligne) ; `Tests/RenderGroundTest.cpp` (`RacingGame.Render.Ground` : choix relu ; nom du parent choisi pour une instance de test).
- `import-report.json` : `stageRender.scan` : nombre de jumeaux, classes couvertes, rapports de couleur appliqués.
- Ne pas modifier `content/`.
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` ; `tools/unreal/build-materials.ps1`, `import-content.ps1 -Stage imola_2024 -Vehicle porsche_992_gt3_cup`, `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles verts ; jumeaux présents pour route, vibreurs, herbe, terre, gravier ; `UnrealScannedSurfaces` absent des manques du garde-fou.
