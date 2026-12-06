# Prompt 06 — Herbe, gravier et terre

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : pelouses non pâles à contre-jour et variées au loin, bacs de gravier en relief, terre et herbe abîmée avec grain, sol sous la forêt non délavé.
- Fichiers de départ : `Track/StageCatalog.cs` (~32-34 : `ApplySoil`, `ApplyGrass`, `ApplyRoad`), `StageMaterials.cs` (`ApplySoil` ~125, `ApplyGrass` ~207, `IsGrass` ~339), `GrassGround.gdshader`, `SoilGround.gdshader`, sections « Sols meubles » et « Herbe » du README de `Track`.
- D'abord établir, par lecture du code, le shader final de `RATL_MAINGRASS`, `RATL_OUTGRASS`, `RATL_GRASS_DAMAGE`(`2`), `RATL_MAINGRAVEL`, `RATL_DIRT`, `outside_satmap` et `ac_ml_*`. L'herbe classée `road` dans `road_materials.json` ne doit pas finir en shader de route : exclusion par clé de `materials_look` (code chez 07 : `fragments/p06.demande.md`, ou retouche non commitée signalée). `RATL_DIRT` sans traitement : le rattacher par clé.
- Réglages : `grass.tint`, `multilayer` (`replaceBase`, `detailStrength`, `roughness`), brillance à contre-jour ; toute nouveauté sous clé, aucune touffe sur les vibreurs.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; compilation et `verify_stage_materials.gd` reportés au prompt 12.
- Critère de sortie : shader avant et après par matériau, réglages, cause de la pâleur dans « Acquis ».
