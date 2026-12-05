# Contrat — objets instanciés : piles, habillage, bibliothèque

Lu par les prompts 05, 06, 18, 19, 20.

## Piles de pneus (`TracksideField.cs`)

- Pile : au moins 2 instances `tyre` dont (x, z) diffèrent de 0,15 m au plus ; regroupement au chargement, `trackside.json` inchangé.
- Pile : `tyre` LOD0 de 0 à 25 m, LOD1 de 25 à 60 m, au-delà un seul objet `tyre_stack` par pile (colonne octogonale Ø 0,65, hauteur 1 mise à l'échelle, 28 triangles au plus, teinte moyenne de la pile), cellules de 100 m. Pneu isolé : règle actuelle (30 / 90 m).
- Ultra : distances × 1,5.
- `verify_trackside.gd` : LOD0 total = instances ; chaque pneu de pile couvert par une colonne.

## Habillage : `content/stages/<id>/dressing.json`

Même schéma que `trackside.json` (repère Godot), chargé par `TracksideField` en plus de lui. Généré par `tools/content/trackside/place_dressing.py` depuis `tools/content/trackside/dressing/<id>.json` : `{"zones":[{"asset":"tent","stationStart":0,"stationEnd":100,"side":"left","offsetMin":25,"offsetMax":60,"count":20,"yaw":"random","seed":1}]}` (`offset` : mètres depuis l'axe ; `yaw` : `random`, `road` ou `facing`). Altitude par lancer vertical sur le sol du GLB ; point sans sol, sur une surface en dur de la piste ou à moins de 1,5 m d'un autre objet : abandonné. Mêmes entrées, mêmes octets.

## Sécurité du placement

Aucune collision ajoutée. Un objet se place derrière le premier obstacle de `obstacles.json` vu depuis l'axe ; exception : panneaux de freinage, à 4 m au moins du bord de piste.

## Bibliothèque `content/trackside/`

Générée par Blender sans interface (`tools/content/blender/trackside/`) ; textures procédurales ou CC0 de 2048 px au plus ; `SOURCES.md` ; aucune image du mod ni photo de référence. Nœuds `LOD0`, `LOD1`, `LOD2`.

| id | Triangles max LOD0 / 1 / 2 |
|---|---|
| `tyre_stack` | 28 (un seul niveau répété) |
| `tent`, `canopy` | 800 / 200 / 24 |
| `chair`, `table`, `barbecue` | 400 / 100 / 12 |
| `flag_pole` (drapeau animé par shader) | 200 / 60 / 12 |
| `brake_board` (300, 200, 100) | 80 / 40 / 12 |
| `marshal_post` | 1200 / 300 / 40 |
| `light_tower`, `screen` | 800 / 200 / 30 |
| `person_*` (8 poses ou teintes au moins) | 2500 / 600 / 60 |
