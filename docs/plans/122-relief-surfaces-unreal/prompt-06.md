# Prompt 06 — Sols et murs : relief borné par classe

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-coeur.md](contrat-coeur.md), [contrat-reglages.md](contrat-reglages.md), [contrat-mesure.md](contrat-mesure.md).

- Objectif : gravier, terre, herbe rase et joints des murs en relief, aux amplitudes publiées, coupé sans coût quand `SurfaceReliefActive()` est faux.
- Voie : celle de l'acquis S5 (prompt 02). Positive : déplacement Nanite (propriétés, réglages de maillage et cvars de l'acquis). Négative : parallax occlusion (fonction moteur de l'acquis). Ne pas rouvrir le choix.
- Fichiers de départ : `tools/unreal/rg_ground_materials.py` (`build_all`, `M_RgGroundSimple`, `M_RgSurfaceLayers`), `tools/unreal/rg_layer_materials.py` (`MF_RgSoilDetail`, `MF_RgWallBlocks`), `tools/unreal/rg_ground_scan.py` (`classes_of`, `build_twins` : rôle Poly Haven et paramètres `Scan*` par classe), `tools/unreal/rg_polyhaven_import.py`, `tools/unreal/rg_constants.py`, `tools/unreal/import_content.py` (`configure_stage_mesh`), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingGroundLook.cpp` (`RacingRender::ApplyGroundLook`), `RacingRenderSettings.cpp`.
- Hauteur par classe : gravier, terre, herbe = carte `Displacement` Poly Haven de la classe (paramètre de texture ajouté aux instances et aux jumeaux `_Scan`, même quand les matériaux scannés sont coupés) ; murs = masque des joints de `MF_RgWallBlocks` (joint creusé). Amplitude = constante publiée de la classe, lue par `rg_constants.py`, jamais en littéral. Gris moyen = surface d'origine (centre 0,5).
- Coupure : `SurfaceReliefActive()` faux → aucun coût de tessellation ou de pas de parallaxe (cvar ou paramètre de collection posé par `ApplyGroundLook`).
- Rapport : bloc `stageRender.displacement` et son échec d'import (contrat).
- Contrôles : `./tools/unreal/build-materials.ps1`, `import-content.ps1` des quatre spéciales, `build.ps1`, `test.ps1` ; captures `-Views relief` et `track` à Sebring, `-rgrelief=1` puis `-rgrelief=0`, `compare-captures.ps1 -PlafondMs 1.0`.
- Critère de sortie : `ecart_luma` ≥ 2 sur `relief-gravier`, `relief-herbe` et `relief-mur` ; surcoût ≤ 1,0 ms ; `-rgrelief=0` neutre contre la référence `p122-ref` (seuils du contrat). Dépassement : réduire la portée (distance d'atténuation, densité) avant l'amplitude.
- Acquis à proposer : voie appliquée, paramètres ajoutés aux maîtres, surcoût et écarts mesurés.
