# Prompt 07 — Chaussée et voie des stands

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : enrobé avec grain, réparations et taches sur `ac_ml_*` de route ; dalles `road_dayt_concrete_001` et `rumbconcrete` moins claires, avec joints et taches ; route non vernie à contre-jour.
- Gomme, marquages et traces du mod (`road_dayt_roadline*`, `roaddetail`, `SKIDS-` masqué, `rdline_dayt_*`) gardés ; `build_marks.py` n'est pas lancé.
- `build_patches.py` : matériaux (route, stands) et stations des stands lus dans `dressing/daytona_patches.json` (modèle : `dressing/road_atlanta_patches.json`) ; sans ce fichier, les autres circuits donnent les mêmes octets (rejoué sur une copie hors dépôt, repères `artifacts/road-uv/<id>/road_frames.json`).
- Fichiers de départ : `build_patches.py`, `Track/RoadRibbons.cs`, `StageMaterials.Road.cs`, `RoadSurface.gdshader`, `content/stages/daytona/road_materials.json`.
- Banking : rubans et taches suivent l'axe de `road_frames.json` ; aucune tache hors du ruban à 31° (relevé de largeur).
- Brillance et albédo des dalles : réglage sous clé de `materials_look` (fragment) ; grain par `multilayer` sur les `ac_ml_*` de route.
- Contrôles : tests Python ; `ribbons.json` généré deux fois : mêmes octets ; `python -I -m json.tool` sur chaque JSON. Compilation et `verify_ribbons.gd` : prompt 12.
- Critère de sortie : rubans par type et réglages dans « Acquis ».
