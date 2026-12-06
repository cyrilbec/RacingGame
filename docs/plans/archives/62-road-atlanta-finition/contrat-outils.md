# Contrat — outils hérités des plans 60 et 61

Noms relevés le 2026-12-05 sur la branche du plan 61, revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`.

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (absent pour Road Atlanta : créé au prompt 05 ; recette `road_atlanta` sans clé `trackside` avant ce prompt ; `stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material`, `teethV`, `plainV`, `axis` ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `"trackside": "../trackside/lots/<id>.json"`. Modèles : lots `sebring` et `long_beach` |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` ; jamais `-Store` depuis un worktree |
| Repères de route | `artifacts/road-uv/road_atlanta/road_frames.json` (créé au prompt 01), option `--frames` des générateurs |
| Vibreurs, objets | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json` ; familles `tyres`, `tyre_front`, `armco`, `fence`), `street_furniture.py` (`pole`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (`stage`, `zones` : `camps`, `brakeBoards`, `corners`, `points`, `rows`, zones de type `bande` (`kind`) ; `personMinAxisMeters`, `blockedGround`) ; modèles `dressing/sebring.json`, `dressing/long_beach.json` |
| Sous-bois et forêt | `place_undergrowth.py --stage content/stages/<id>` (lignes `"origin": "undergrowth"` de `vegetation.json`) ; la clé `undergrowth` de `dressing/<id>_horizon.json` choisit le mode **ville** (Long Beach) |
| Chaussée | `build_patches.py` (`patch`, `stain` de `ribbons.json`), client `Track/RoadRibbons.cs` ; `dressing/<id>_road.json` déclenche le mode ville de `build_marks.py` : ne pas le créer |
| Clés de `materials_look.json` | `families` (`family`, `match`), `familiesMinQuality`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `grass.tint`, `look`, `walls`, `multilayer`, `vegetation.alphaFloor`, `underpasses`, `lights`, `underpassCasters` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` (plus `coque`, présente à Long Beach) |
| Bibliothèque d'objets | `content/trackside/assets.json` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `pole`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : `live_oak`, `laurel_oak`, `slender_oak`, `slash_pine`, `scrub`, `saw_palmetto`, `washingtonia`, `sabal` |
| Inventaire | `inventory_glb.py --stage <dossier> --output <tsv>` (lecture seule) |

## Inventaire du GLB

`C:\Projets\RacingGame-ressources\references\road_atlanta\inventaire.tsv` (prompt 01), une ligne par matériau : `index`, `materiau`, `alpha_mode`, `images`, `tailles`, `blanc`, `alpha`, `maillages`, `noeuds`, `triangles`, `composantes`, `long_med`, `larg_med`, `haut_med` et leurs `_p10_p90`, boîte `xmin`…`zmax` (repère Godot), `station_min/med/max`, `dist_min/med/max`. Circuit fermé de 4086 m.

## Repères des virages

Station médiane (m, sur 4086 m), d'après les nœuds `VISKRB.Tn`, `Tn_Skid*` (médiane des nœuds Skid/VISKRB, plage des nœuds `Tn_Twal*` entre parenthèses) :

| Virage | Station médiane | Plage nœuds | Base |
|---|---|---|---|
| T1 | 486 | 466-679 | VISKRB.T1 |
| T2 | 799 | 799 | VISKRB.T2 |
| T3 | 848 | 842-1081 | Skids |
| T5 | 1537 | 1498-1568 | Twal seul (pas de Skid) |
| T6 | 2016 | 2001-2064 | Skids |
| T7 | 2181 | 2160-2284 | Skids |
| T10 | 3548 | 3449-3670 | Skids |
| T12 | 3839 | 3810-4007 | Skids (nœud Twal à station ~0 : repli de la boucle, ignoré) |

T4, T8, T9, T11 : aucun nœud `Tn_*` dans le GLB. Repères de route (`artifacts/road-uv/road_atlanta/road_frames.json`) : 2049 repères, L = 4086,1 m, h = 12,0 m.

## Défauts parqués de l'archive 61 touchant ces outils

- Palmiers : mouchetis autour des couronnes et palmiers sombres restés après `replace_palms.py` (`contexte.md` du 61) : à juger au prompt 14. Georgie : aucun palmier (règle ci-dessous).
- Végétation : GLB Sebring absents du worktree (échec connu du 61, prompt 21) : rien à faire ici.
- Lot Long Beach : fragment `p03.lot.json` (clé `palms`) fusionné dans `lots/long_beach.json` au 61 ; aucun reste.
- Hors outils, non repris : bannières sur grillage semi-transparentes, murs blancs surexposés, fontaine peu visible ; ondes de pluie (prompt 17 du 61).

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Road Atlanta ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée. Circuit de Géorgie : aucun palmier (`saw_palmetto`, `sabal`, `washingtonia`).
