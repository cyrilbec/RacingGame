# Contrat — outils hérités des plans 60 à 62

Noms relevés le 2026-12-06 sur `main` (plans 61 et 62 fusionnés au lancement), revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`.

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (`stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material` (chaîne ou liste), `teethV`, `plainV`, `axis` ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `"trackside": "../trackside/lots/<id>.json"`. Modèles : lots `sebring`, `long_beach`, `road_atlanta` |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` ; jamais `-Store` depuis un worktree (réservé au prompt 15, dépôt principal) |
| Repères de route | `artifacts/road-uv/daytona/road_frames.json` (créé au prompt 01), option `--frames` des générateurs |
| Vibreurs, objets | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json` ; familles `tyres`, `tyre_front`, `armco`, `fence`), `street_furniture.py` (`pole`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (`stage`, `zones` : `camps`, `brakeBoards`, `corners`, bandes, `points`, `rows` ; `personMinAxisMeters`, `blockedGround`) ; modèles `dressing/sebring.json`, `long_beach.json`, `road_atlanta.json` |
| Sous-bois et forêt | `place_undergrowth.py --stage content/stages/<id>` ; clé `rural` de `dressing/<id>_horizon.json` (plan 62) ; `undergrowth` = mode ville (Long Beach) |
| Chaussée | `build_patches.py` (`patch`, `stain` de `ribbons.json`), `dressing/<id>_patches.json` (plan 62), client `Track/RoadRibbons.cs` ; `dressing/<id>_road.json` déclenche le mode ville de `build_marks.py` : ne pas le créer |
| Clés de `materials_look.json` | `families` (`family`, `match`), `familiesMinQuality`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `grass.tint`, `look`, `walls`, `multilayer`, `vegetation.alphaFloor`, `underpasses`, `lights`, `underpassCasters` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` |
| Bibliothèque d'objets | `content/trackside/assets.json` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `pole`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : `washingtonia`, `sabal`, `saw_palmetto`, `slash_pine`, `scrub`, `live_oak`, `laurel_oak`, `slender_oak` |
| Inventaire | `inventory_glb.py --stage <dossier> --output <tsv>` (lecture seule) |

## Inventaire du GLB

`C:\Projets\RacingGame-ressources\references\daytona\inventaire.tsv` (prompt 01), une ligne par matériau : `index`, `materiau`, `alpha_mode`, `images`, `tailles`, `blanc`, `alpha`, `maillages`, `noeuds`, `triangles`, `composantes`, `long_med`, `larg_med`, `haut_med` et leurs `_p10_p90`, boîte `xmin`…`zmax` (repère Godot), `station_min/med/max`, `dist_min/med/max`. Circuit fermé, 5 729 m annoncés.

## Repères du circuit

À remplir par le prompt 01 : virages, chicanes, banking, voie des stands, tunnel de l'infield, tribunes (stations).

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Daytona ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée.
