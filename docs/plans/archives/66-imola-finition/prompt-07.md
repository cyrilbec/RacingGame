# Prompt 07 — Chaussée et voie des stands

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : enrobé avec grain, réparations et taches sur `asphalt.001`, `asphalt_dark.001`, `asph_old.001`, `groove.001` (rôles du prompt 01) ; dalles et béton de la voie des stands (`pit_conc.001`) avec joints et taches ; route non vernie à contre-jour.
- Marquages et gomme du modèle (`imola_paint.001`, `imola_a` à `imola_d.001`, `rubber.bin`) gardés ; `build_marks.py` n'est pas lancé.
- `build_patches.py` : matériaux (route, stands) et stations des stands lus dans `dressing/imola_2024_patches.json` (modèle : `dressing/daytona_patches.json`) ; sans ce fichier, les autres circuits donnent les mêmes octets (rejoué sur une copie hors dépôt, repères `artifacts/road-uv/<id>/road_frames.json`).
- Fichiers de départ : `build_patches.py`, `Track/RoadRibbons.cs`, `StageMaterials.Road.cs`, `RoadSurface.gdshader`, `content/stages/imola_2024/road_materials.json`.
- Rubans et taches suivent l'axe de `road_frames.json` ; aucune tache hors du ruban (relevé de largeur) ; trois virages lents au moins vérifiés (stations du prompt 01).
- Brillance et albédo : réglage sous clé de `materials_look` (fragment) ; grain par `multilayer` sur les matériaux de route (un seul matériau par fragment : sols chez 06).
- Contrôles : tests Python ; `ribbons.json` généré deux fois : mêmes octets ; `python -I -m json.tool` sur chaque JSON. Compilation et `verify_ribbons.gd` : prompt 12.
- Critère de sortie : rubans par type et réglages dans « Acquis ».
