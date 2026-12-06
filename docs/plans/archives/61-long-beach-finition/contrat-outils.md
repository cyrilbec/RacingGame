# Contrat — outils hérités du plan 60

Lu par tous les prompts sauf 20. Noms relevés au prompt 01 ; le plan 60 est fusionné (habillage, `place_undergrowth.py` et `person_*` présents). Scripts Python : `tools/content/trackside/` ; scripts de contrôle : `tools/godot/`.

| Besoin | Outil du plan 60 |
|---|---|
| Lot d'un circuit (`kerbs`, `objects.families` image -> famille, `buildings`) | `tools/content/trackside/lots/<id>.json` ; recette `tools/content/assetto_corsa/recipes/<id>.json`, clé `trackside`. Seul Sebring a les deux : `lots/long_beach.json` et la clé de Long Beach sont à créer |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` (`build_trackside.py`, `glb_edit.py`) ; jamais `-Store` depuis un worktree |
| Vibreurs, objets, retraits | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json`, familles `tyres`, `tyre_front`, `armco`, `fence`), `replace_building.py` (relevés dans `buildings/`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (clés `stage`, `zones`) -> `content/stages/<id>/dressing.json` ; client `Track/TracksideField.cs`, `TracksideFlag.cs`, `TracksideSway.cs` ; `verify_trackside.gd` |
| Rubans de chaussée | `ribbons.json` : `build_slabs.py` (aussi `slabs.json`), `build_patches.py`, `build_marks.py` ; client `Track/RoadRibbons.cs`, `.gdshader` ; `verify_ribbons.gd` |
| Familles et aspect | `materials_look.json` : `version`, `families` (`family`, `match`), `familiesMinQuality` (`"Haut"` ; absent : Ultra seul), `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `slabs`, `grass`, `look` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` (`Track/SurfaceFamilies.cs`, `StageMaterials.Families.cs`, `Grillage.gdshader`) ; `verify_stage_materials.gd` |
| Bibliothèque d'objets | `content/trackside/` (`assets.json`, clé `lodMeters`), générée par `tools/content/blender/trackside/build-trackside-library.ps1` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `hotel_t7`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : `live_oak`, `laurel_oak`, `slender_oak`, `washingtonia`, `sabal`, `saw_palmetto`, `scrub`, `slash_pine` ; `tools/content/blender/vegetation/` ; `verify_vegetation.gd` |
| Sous-bois | `place_undergrowth.py --stage content/stages/<id>` (lignes `"origin": "undergrowth"` de `vegetation.json`) |

État de Long Beach : `materials_look.json` n'a que `version` et `families` (`pneus`, `metal`, `beton`) ; `vegetation.json` : 682 arbres (337 `washingtonia`, 195 `laurel_oak`, 69 `sabal`, 65 `slender_oak`, 16 `live_oak`) ; ni `kerbs.json`, ni `trackside.json`, ni `ribbons.json`, ni `dressing.json`.

Documentation : `tools/content/trackside/README.md`, `content/stages/README.md`, `src/clients/RacingGame.Client.Godot/Track/README.md`.

## Inventaire du GLB

`python -I tools/content/trackside/inventory_glb.py --stage content/stages/long_beach --output C:\Projets\RacingGame-ressources\references\long_beach\inventaire.tsv` (lecture seule, environ 100 s). TSV UTF-8, une ligne par matériau du GLB d'origine (1073 ; filtrer par `index`, les noms se répètent).

| Colonnes | Contenu |
|---|---|
| `index`, `materiau`, `alpha_mode` | index et nom glTF, `OPAQUE`, `MASK` ou `BLEND` |
| `images`, `tailles`, `blanc`, `alpha` | listes séparées par `\|`, même ordre, couleur de base en tête : nom, `LxH`, part des pixels R, V et B ≥ 250, part des pixels d'alpha < 250 (`-` : sans canal alpha). `-` seul : sans image. Textures des seuls matériaux du GLB, pas celles de `materials.json` |
| `maillages`, `noeuds`, `triangles`, `composantes` | nombre de maillages, 3 premiers noms de nœuds (`\|`), nombre de triangles, composantes connexes (sommets soudés à 2 mm, par matériau) |
| `long_med`, `larg_med`, `haut_med` | dimensions médianes des composantes (m) : longueur et largeur selon l'axe principal en plan, hauteur |
| `long_p10_p90`, `larg_p10_p90`, `haut_p10_p90` | étalement, `p10\|p90` |
| `xmin`, `ymin`, `zmin`, `xmax`, `ymax`, `zmax` | boîte englobante, repère Godot (`y` vertical) |
| `station_min`, `station_med`, `station_max`, `dist_min`, `dist_med`, `dist_max` | station et distance horizontale à l'axe de `route.json` (m), sur 2000 centres de triangles au plus par matériau ; circuit fermé : une station min proche de 0 avec une max proche de 3192 peut venir du passage de la ligne |

## Règles

Toute nouveauté est pilotée par un fichier ou une clé de Long Beach ; les autres circuits ne changent pas. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`) ; inventaire et photos éventuelles : `C:\Projets\RacingGame-ressources\references\long_beach\`, jamais en texture ; aucune marque réelle ajoutée.
