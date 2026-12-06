# Prompt 06 — Herbe, sable et sols

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : pelouses (`grass.001`, `green.001`) non pâles à contre-jour et variées au loin ; accotements, bacs à gravier et dégagements d'après l'inventaire, avec grain et relief.
- D'abord relever par script la nature de chaque matériau de sol (nappe, touffes 3D, cartes), son étendue (stations, distances) et son rôle dans `road_materials.json`. Décision bornée : touffes lointaines masquées par `hiddenNodes`/distance, ou remplacées par l'herbe du client si elle y suffit ; physique et surfaces inchangées.
- Fichiers de départ : `Track/StageCatalog.cs` (`ApplySoil`, `ApplyGrass`, `ApplyRoad`), `StageMaterials.cs` (`ApplySoil`, `ApplyGrass`, `IsGrass`), `GrassGround.gdshader`, `SoilGround.gdshader`, sections « Sols meubles » et « Herbe » du README de `Track`.
- D'abord établir, par lecture du code, le shader final de chaque matériau de sol. Un sol classé `road` dans `road_materials.json` ne doit pas finir en shader de route sans raison : exclusion par clé de `materials_look` (code chez 07 : `fragments/p06.demande.md`).
- Réglages : `grass.tint`, `multilayer` (`replaceBase`, `detailStrength`, `roughness`), brillance à contre-jour ; toute nouveauté sous clé, aucune touffe sur les vibreurs.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; compilation et `verify_stage_materials.gd` reportés au prompt 12.
- Critère de sortie : shader avant et après par matériau, nature des sols, réglages dans « Acquis ».
