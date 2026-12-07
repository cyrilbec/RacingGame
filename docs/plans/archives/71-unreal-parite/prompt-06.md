# Prompt 06 — Herbe écrasée, ornières et bas-côtés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-portage.md](contrat-portage.md).

- Objectif : Unreal lit les textures d'herbe écrasée et d'ornières (nouveaux `kind` de `rg_host_copy_road_texture`, par révision, au plus une fois par image, motif de `RacingRoadTextures.cpp`) et la carte des bas-côtés de la description ; `M_RgGrassBlade` et `M_RgGroundSimple` les appliquent comme `GrassGround.gdshader`, `SoilGround.gdshader` et `Verge.gdshaderinc`. Interrupteur d'effet actif par défaut.
- Fichiers de départ : ligne « Herbe écrasée, ornières, bas-côtés » du contrat ; `RacingRoadTextures.cpp` (envoi par révision), `RacingGrass.cpp`, `tools/unreal/rg_grass.py`, `tools/unreal/rg_ground_materials.py`, `tools/unreal/rg_scene.py` (plan 69).
- Validation : `./tools/unreal/build-materials.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : build, matériaux et tests verts. Essai en jeu à lister : sortie dans l'herbe et dans le gravier à Imola, traces visibles, bas-côtés comme sous Godot.
