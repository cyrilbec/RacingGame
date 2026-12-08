# Prompt 05 — Unreal : relief Nanite

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-sol.md](contrat-sol.md), [contrat-sondes.md](contrat-sondes.md), [contrat-reglages.md](contrat-reglages.md).

- Préalable : S5 positive ; sinon `Fait` sans changement, acquis « S5 négative, relief non déclaré ».
- Objectif : `UnrealNaniteDisplacement` et `UnrealDisplacementDetail` selon le contrat du sol (section Relief) et les noms exacts de S5.
- Fichiers de départ : `src/clients/RacingGame.Client.Unreal/Config/DefaultEngine.ini` (activation de projet de S5, si nécessaire) ; `tools/unreal/rg_ground_materials.py` (sortie de déplacement des maîtres de sol, sur la hauteur du scan, jumeaux et instances d'origine) ; `tools/unreal/import_content.py` (`configure_stage_mesh` ~210 : réglage de déplacement des maillages Nanite de sol ; rapport `stageRender.displacement`, échec si un relief dépasse le tableau) ; `RacingGroundLook.cpp` (prompt 04 : `DisplacementScale` par classe sur les MID de `RacingRoadSurface`, variables de S5) ; `RacingRenderSettings.cpp` (`case` d'une ligne chacun) ; `Tests/RenderGroundTest.cpp` (ajout : échelle par classe pour 0, 1, 2 ; variable de finesse pour 0, 1, 2).
- Physique inchangée : aucune modification hors du client Unreal et de `tools/unreal/`.
- Scénarios d'itération : `RG_ONLY=rendu :|frontière : client Unreal` ; `build-materials.ps1`, `import-content.ps1 -Stage imola_2024 -Vehicle porsche_992_gt3_cup`, `build.ps1`, `test.ps1`.
- Critère de sortie : contrôles verts ; rapport : piste et vibreurs ≤ 3 mm, hors piste ≤ 30 mm ; réglages absents des manques du garde-fou.
