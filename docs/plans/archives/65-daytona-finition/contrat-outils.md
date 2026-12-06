# Contrat — outils hérités des plans 60 à 62

Noms relevés le 2026-12-06 sur `main` (plans 61 et 62 fusionnés au lancement), revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`.

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (`stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material` (chaîne ou liste), `teethV`, `plainV`, `axis` (facultatif, défaut `road`) ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `"trackside": "../trackside/lots/<id>.json"`. Modèles : lots `sebring`, `long_beach`, `road_atlanta` |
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

Relevé du 2026-12-06 sur `content/stages/daytona/daytona.glb` (station et distance à l'axe de `road_frames.json` ; stations en mètres). Chicanes : aucun nœud nommé, aucun repère.

| Repère | Nœuds | Station min / méd / max | Dist. méd. à l'axe | Note |
|---|---|---|---|---|
| Virages (flèches) | `obj_dayt_turn_arrow_001*` (10) | 276 / 3583 / 5622 | 10,1 m | Marquage au sol ; étendue large, par sous-ensemble |
| Banking (éclairage) | `banklights_*` (9) | 2425 / 3169 / 5058 | 9,0 m | Y 14,8 à 21,7 m ; aucun nœud « banking » |
| Vibreurs (bordures) | `1KERB_beton1`, `1KERB_beton2` (2) | 671 / 1787 / 1922 | 3,5 m | Autres : `1KERB_RUMBBLE_*` (5), `1KERB_0` |
| Dégagement | `RUNOFFEDGE_1…4` (4) | 580 / 1402 / 4042 | 4,1 m | Y -7,3 à -6,4 m |
| Commissaires | `marshalls_*` (7) | 35 / 2888 / 5736 | 38,2 m | Dont `marshalls_on_tower` |
| Voie des stands | `1PITLANE-main-00`, `-01` (2) | 3 / 293 / 5731 | 56,9 m | Bornes brutes : repli près de 0 et 5736 à vérifier avant usage |
| Tunnel de l'infield | `obj_dayt_tunnel_001_lightgeo_lod0tm` (1) | 4964 / 4971 / 4979 | 46,8 m | Boîte x -137…-124, z -686…-673 |
| Tribunes (bâtiments) | `bldg_dayt_grandstand*` (10) | 172 / 1059 / 2097 | 42,0 m | Hors tribunes montantes |
| Tribunes montantes | `bldg_dayt_rising_grandstand*` (40) | 0 / 2316 / 5736 | 50,9 m | Étendue complète ; à découper par nœud |

## Défauts parqués des archives 61 et 62 touchant ces outils

- `build_kerbs.py` : « un seul matériau par lot » (archive 62) : corrigé sur `main` (`kerbs.material` accepte une liste). Rien à faire.
- `build_patches.py` : réglages par défaut sur Sebring (stations des stands en dur, `dressing/<id>_patches.json` pour surcharger) (archive 62) : Daytona doit fournir son fichier `dressing/daytona_patches.json`.
- `place_undergrowth.py` : `saw_palmetto` et `scrub` en dur, mode hors ville (archive 62) : essences de Floride, acceptables pour Daytona ; ne pas reprendre pour un circuit de Géorgie.
- Végétation Sebring : GLB absents du worktree (archive 61, prompt 21) : hors Daytona, rien à faire ici.
- Outils du plan 61 absents de `main` (archive 62) : présents sur `main` au 2026-12-06 ; `inventory_glb.py`, `street_furniture.py`, `place_horizon.py` et les clés `walls`, `multilayer`, `underpasses` vérifiés par grep.
- Non repris (archive 61, hors outils) : bannières sur grillage semi-transparentes, murs blancs surexposés, fontaine peu visible, ondes de pluie.

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Daytona ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée.
