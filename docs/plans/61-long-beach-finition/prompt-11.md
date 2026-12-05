# Prompt 11 — Façades et vitrages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : vitres réfléchissantes (59 matériaux `*lass*`), brique, crépi, béton et tôle avec relief ; centre de congrès et sa fresque nets ; tours lointaines non plates.
- Classement par familles (`vitrage`, `crepi`, `beton`, `tole`), expressions relevées sur images ; les textures peintes (fresques, enseignes) restent.
- Sondes de reflet : vérifier leur effet le long des rues (`Track/RoadReflectionProbes.cs`).
- Contrôles : `verify_stage_materials.gd` ; vues `facades`, `tour*`, sec et mouillé.
- Critère de sortie : planche `lb-p11` ; comptes par famille et `gpu_ms` dans « Acquis ».
