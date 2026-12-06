# Contrat — outils hérités des plans 60 à 65

Noms relevés le 2026-12-06 sur le plan 65 (fusionné au lancement), revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`. Identifiant du circuit : `imola_2024` (dossier `content/stages/imola_2024`).

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (`stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material` (chaîne ou liste), `teethV`, `plainV`, `axis` ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; modèles : lots `sebring`, `long_beach`, `road_atlanta`, `daytona`. Liaison à la chaîne : clé `"trackside"` d'une recette `tools/content/assetto_corsa/recipes/<id>.json` ; Imola n'a pas de recette (circuit Sketchfab) : le prompt 01 tranche et note le mécanisme |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage imola_2024 [-SkipGodot] [-Restore]` ; jamais `-Store` depuis un worktree (réservé au prompt 15, dépôt principal) |
| Repères de route | `artifacts/road-uv/imola_2024/road_frames.json` (créé au prompt 01 ; fixture `tools/content/road_uv/imola_road_frames.json`), option `--frames` des générateurs |
| Vibreurs, objets | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json` ; familles `tyres`, `tyre_front`, `armco`, `fence`), `street_furniture.py` (`pole`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (`stage`, `zones` : `camps`, `brakeBoards`, `corners`, bandes, `points`, `rows` ; `personMinAxisMeters`, `blockedGround`) ; modèles `dressing/sebring.json`, `long_beach.json`, `road_atlanta.json`, `daytona.json` |
| Sous-bois et forêt | `place_undergrowth.py --stage content/stages/<id>` ; clé `rural` de `dressing/<id>_horizon.json` ; `undergrowth` = mode ville (Long Beach) |
| Chaussée | `build_patches.py` (`patch`, `stain` de `ribbons.json`), `dressing/<id>_patches.json`, client `Track/RoadRibbons.cs` ; `dressing/<id>_road.json` déclenche le mode ville de `build_marks.py` : ne pas le créer |
| Clés de `materials_look.json` | `families` (`family`, `match`), `familiesMinQuality`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `grass.tint`, `look`, `walls`, `multilayer`, `vegetation.alphaFloor`, `underpasses`, `lights`, `underpassCasters` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` |
| Bibliothèque d'objets | `content/trackside/assets.json` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `pole`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : existantes (`live_oak`, `laurel_oak`, `slender_oak`, `washingtonia`, `sabal`, `saw_palmetto`, `scrub`, `slash_pine`) et trois nouvelles d'Émilie-Romagne : `plane_tree` (platane), `lombardy_poplar` (peuplier d'Italie), `italian_cypress` (cyprès d'Italie) ; méthode : `content/vegetation/README.md`, lanceur `tools/content/blender/vegetation/build-vegetation.ps1 -Species <id> -NoPreview` |
| Inventaire | `inventory_glb.py --stage <dossier> --output <tsv>` (lecture seule) |

## Inventaire du GLB

`C:\Projets\RacingGame-ressources\references\imola_2024\inventaire.tsv` (prompt 01), une ligne par matériau : `index`, `materiau`, `alpha_mode`, `images`, `tailles`, `blanc`, `alpha`, `maillages`, `noeuds`, `triangles`, `composantes`, `long_med`, `larg_med`, `haut_med` et leurs `_p10_p90`, boîte `xmin`…`zmax` (repère Godot), `station_min/med/max`, `dist_min/med/max`. Circuit fermé, 4 940 m, sans dévers.

## Repères du circuit

À remplir par le prompt 01 : sens du tour, virages (Tamburello, Villeneuve, Tosa, Piratella, Acque Minerali, Variante Alta, Rivazza, Variante Bassa : stations relevées sur `road_frames.json`), voie des stands, tribunes et bâtiments éventuels du modèle (stations).

## Règles

Toute nouveauté est pilotée par un fichier ou une clé d'Imola ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée ; attribution CC-BY du modèle conservée.
