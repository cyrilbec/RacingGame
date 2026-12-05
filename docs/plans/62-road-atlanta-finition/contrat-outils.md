# Contrat — outils hérités des plans 60 et 61

Noms relevés le 2026-12-05 sur la branche du plan 61, revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`.

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (`stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material`, `teethV`, `plainV`, `axis` ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `"trackside": "../trackside/lots/<id>.json"`. Modèles : lots `sebring` et `long_beach` |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` ; jamais `-Store` depuis un worktree |
| Repères de route | `artifacts/road-uv/road_atlanta/road_frames.json` (créé au prompt 01), option `--frames` des générateurs |
| Vibreurs, objets | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json` ; familles `tyres`, `tyre_front`, `armco`, `fence`), `street_furniture.py` (`pole`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (`stage`, `zones` : `camps`, `brakeBoards`, `corners`, bandes, `points`, `rows` ; `personMinAxisMeters`, `blockedGround`) ; modèles `dressing/sebring.json`, `dressing/long_beach.json` |
| Sous-bois et forêt | `place_undergrowth.py --stage content/stages/<id>` (lignes `"origin": "undergrowth"` de `vegetation.json`) ; la clé `undergrowth` de `dressing/<id>_horizon.json` choisit le mode **ville** (Long Beach) |
| Chaussée | `build_patches.py` (`patch`, `stain` de `ribbons.json`), client `Track/RoadRibbons.cs` ; `dressing/<id>_road.json` déclenche le mode ville de `build_marks.py` : ne pas le créer |
| Clés de `materials_look.json` | `families` (`family`, `match`), `familiesMinQuality`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `grass.tint`, `look`, `walls`, `multilayer`, `vegetation.alphaFloor`, `underpasses`, `lights`, `underpassCasters` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` |
| Bibliothèque d'objets | `content/trackside/assets.json` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `pole`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : `live_oak`, `laurel_oak`, `slender_oak`, `slash_pine`, `scrub`, `saw_palmetto`, `washingtonia`, `sabal` |
| Inventaire | `inventory_glb.py --stage <dossier> --output <tsv>` (lecture seule) |

## Inventaire du GLB

`C:\Projets\RacingGame-ressources\references\road_atlanta\inventaire.tsv` (prompt 01), une ligne par matériau : `index`, `materiau`, `alpha_mode`, `images`, `tailles`, `blanc`, `alpha`, `maillages`, `noeuds`, `triangles`, `composantes`, `long_med`, `larg_med`, `haut_med` et leurs `_p10_p90`, boîte `xmin`…`zmax` (repère Godot), `station_min/med/max`, `dist_min/med/max`. Circuit fermé de 4086 m.

## Repères des virages

À remplir par le prompt 01.

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Road Atlanta ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée. Circuit de Géorgie : aucun palmier (`saw_palmetto`, `sabal`, `washingtonia`).
