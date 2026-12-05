# Prompt 07 — Chaussée et voie des stands

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : enrobé avec grain, réparations et taches ; route non vernie à contre-jour ; dalle `RATL_CONC_PITS` moins claire, avec taches.
- Gomme et traces du mod (`GROOVE`, `RATL_SKIDS2`, `RATL_SKIDS3`, `ratl_roadlines`) gardées ; `build_marks.py` n'est pas lancé.
- `build_patches.py` : matériaux (route, stands) et stations des stands (`PIT_MATERIAL` ~30, `PIT_STATIONS` ~31) lus dans `dressing/road_atlanta_patches.json` (nouveau) ; sans ce fichier, Sebring donne les mêmes octets (rejoué sur une copie hors dépôt, repères `artifacts/road-uv/sebring/road_frames.json`).
- Fichiers de départ : `build_patches.py`, `Track/RoadRibbons.cs`, `StageMaterials.Road.cs` (~40-60), `RoadSurface.gdshader`, `content/stages/road_atlanta/road_materials.json`.
- Brillance et albédo de la dalle : réglage sous clé de `materials_look` (fragment) ; grain par `multilayer` sur les `ac_ml_*` de route.
- Contrôles : tests Python ; `ribbons.json` généré deux fois : mêmes octets ; `python -I -m json.tool` sur chaque JSON. Compilation et `verify_ribbons.gd` : prompt 12.
- Critère de sortie : rubans par type et réglages dans « Acquis ».
