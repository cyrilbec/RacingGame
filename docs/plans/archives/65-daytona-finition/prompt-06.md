# Prompt 06 — Herbe, sable et sols

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : pelouses non pâles à contre-jour et variées au loin, accotements et bacs (`shldr_dayt_drymud_002`, `shldr_dayt_crosshatch_001`, `terr_dayt_lakerubble_001`, `terr_dayt_redtile_001`, `ac_ml_0` à `5`, `satbg`) avec grain et relief.
- `GRASS_FIELD_01` (0,95 M triangles, nœuds `BBgrass-`, `1GRASS-`) : d'abord relever par script ce que c'est (touffes 3D, nappe, cartes) et où (stations, distances). Décision bornée : touffes lointaines masquées par `hiddenNodes`/distance, ou remplacées par l'herbe du client si elle y suffit ; physique et surfaces inchangées (`visualKeepPhysical`).
- Fichiers de départ : `Track/StageCatalog.cs` (`ApplySoil`, `ApplyGrass`, `ApplyRoad`), `StageMaterials.cs` (`ApplySoil`, `ApplyGrass`, `IsGrass`), `GrassGround.gdshader`, `SoilGround.gdshader`, sections « Sols meubles » et « Herbe » du README de `Track`.
- D'abord établir, par lecture du code, le shader final de chaque matériau de sol. Un sol classé `road` dans `road_materials.json` ne doit pas finir en shader de route sans raison : exclusion par clé de `materials_look` (code chez 07 : `fragments/p06.demande.md`).
- Réglages : `grass.tint`, `multilayer` (`replaceBase`, `detailStrength`, `roughness`), brillance à contre-jour ; toute nouveauté sous clé, aucune touffe sur les vibreurs.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; compilation et `verify_stage_materials.gd` reportés au prompt 12.
- Critère de sortie : shader avant et après par matériau, nature de `GRASS_FIELD_01`, réglages dans « Acquis ».
