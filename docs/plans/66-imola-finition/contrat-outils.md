# Contrat — outils hérités des plans 60 à 65

Noms relevés le 2026-12-06 sur le plan 65 (fusionné au lancement), revérifiés au prompt 01. Scripts Python : `tools/content/trackside/` ; contrôles : `tools/godot/`. Formats détaillés (lire la section utile) : README de `tools/content/trackside/`, de `content/stages/` et de `src/clients/RacingGame.Client.Godot/Track/`. Identifiant du circuit : `imola_2024` (dossier `content/stages/imola_2024`).

| Besoin | Outil |
|---|---|
| Lot d'un circuit | `lots/<id>.json` (`stage`, `stationStart`, `stationEnd`, `pitchMeters`, `heightMeters`, `kerbs` : `material` (chaîne ou liste), `teethV`, `plainV`, `axis` ; `objects` : `stationStart`, `stationEnd`, `families` image -> famille) ; modèles : lots `sebring`, `long_beach`, `road_atlanta`, `daytona`. Liaison à la chaîne : clé `"trackside"` d'une recette `tools/content/assetto_corsa/recipes/<id>.json` ; Imola n'a pas de recette (circuit Sketchfab) : `build-trackside.ps1` trouve le lot par nom, `lots/<Stage>.json` (aucune recette requise ; sans lot : code 0, rien modifié) ; le lot `lots/imola_2024.json` est créé par le prompt 05 |
| Chaîne réversible du GLB | `./tools/content/build-trackside.ps1 -Stage imola_2024 [-SkipGodot] [-Restore]` ; jamais `-Store` depuis un worktree (réservé au prompt 15, dépôt principal) |
| Repères de route | `artifacts/road-uv/imola_2024/road_frames.json` (créé au prompt 01 ; pas de fixture versionnée pour Imola), option `--frames` des générateurs |
| Vibreurs, objets | `build_kerbs.py` (`kerbs.json`), `place_objects.py` (`trackside.json` ; familles `tyres`, `tyre_front`, `armco`, `fence`), `street_furniture.py` (`pole`) |
| Habillage | `place_dressing.py`, `dressing/<id>.json` (`stage`, `zones` : `camps`, `brakeBoards`, `corners`, bandes, `points`, `rows` ; `personMinAxisMeters`, `blockedGround`) ; modèles `dressing/sebring.json`, `long_beach.json`, `road_atlanta.json`, `daytona.json` |
| Sous-bois et forêt | `place_undergrowth.py --stage content/stages/<id>` ; clé `rural` de `dressing/<id>_horizon.json` ; `undergrowth` = mode ville (Long Beach) |
| Chaussée | `build_patches.py` (`patch`, `stain` de `ribbons.json`), `dressing/<id>_patches.json`, client `Track/RoadRibbons.cs` ; `dressing/<id>_road.json` déclenche le mode ville de `build_marks.py` : ne pas le créer |
| Clés de `materials_look.json` | `families` (`family`, `match`), `familiesMinQuality`, `opaque`, `road`, `hiddenNodes`, `flagNodes`, `streaks`, `grass.tint`, `look`, `walls`, `multilayer`, `vegetation.alphaFloor`, `underpasses`, `lights`, `underpassCasters` ; familles `beton`, `metal`, `pneus`, `grillage`, `tole`, `toile`, `crepi`, `vitrage`, `vehicule` |
| Bibliothèque d'objets | `content/trackside/assets.json` : `tyre`, `tyre_stack`, `armco_rail`, `armco_post`, `fence_post`, `pole`, `tent`, `canopy`, `table`, `chair`, `barbecue`, `flag_pole`, `brake_board_100/200/300`, `marshal_post`, `light_tower`, `screen`, `person_stand_a/b`, `person_sit_a/b`, `person_cheer_a/b`, `person_marshal_a/b` |
| Végétation | `content/vegetation/species.json` : existantes (`live_oak`, `laurel_oak`, `slender_oak`, `washingtonia`, `sabal`, `saw_palmetto`, `scrub`, `slash_pine`, `canary_palm`, `ficus`, `jacaranda`, `eucalyptus`, `loblolly_pine`, `tulip_poplar`, `sweetgum`, `hickory`) et trois nouvelles d'Émilie-Romagne : `plane_tree` (platane), `lombardy_poplar` (peuplier d'Italie), `italian_cypress` (cyprès d'Italie) ; méthode : `content/vegetation/README.md`, lanceur `tools/content/blender/vegetation/build-vegetation.ps1 -Species <id> -NoPreview` |
| Inventaire | `inventory_glb.py --stage <dossier> --output <tsv>` (lecture seule) |

## Inventaire du GLB

`C:\Projets\RacingGame-ressources\references\imola_2024\inventaire.tsv` (prompt 01), une ligne par matériau : `index`, `materiau`, `alpha_mode`, `images`, `tailles`, `blanc`, `alpha`, `maillages`, `noeuds`, `triangles`, `composantes`, `long_med`, `larg_med`, `haut_med` et leurs `_p10_p90`, boîte `xmin`…`zmax` (repère Godot), `station_min/med/max`, `dist_min/med/max`. Circuit fermé, 4 940 m, sans dévers.

## Repères du circuit

Relevés au prompt 01 sur `road_frames.json` (2478 repères, pas 2 m, L = 4940,4 m, demi-largeur 12 m ; colonnes : station, x, z, hauteur ; départ station 0 en (387, -257)). Sens : station croissante, anti-horaire (virages à gauche dominants). Stations des virages d'après la courbure sur 60 m (positif = gauche), à confirmer à l'œil si besoin :

| Repère | Station (m) | Note |
|---|---|---|
| Ligne de départ, pont de départ | 0 et ~51 | `StartBridge*`, feux (`red_light`, `green_light`) st 51 |
| Tamburello | ~718 | gauche 66° (zone 680-742) |
| Villeneuve | ~776 | droite 53° (752-812) |
| Tosa | ~1728 | gauche 105° (1670-1794) |
| Piratella | ~2356 | gauche 65° (2306-2400) |
| Acque Minerali | 2470-2550 | enchaînement gauche, 4 pointes (2474, 2502, 2524, 2548) |
| Variante Alta | ~2750 à ~2916 | droite 46° (2750), droite 82° (2876), gauche 32° (2916) |
| Rivazza | ~3354 à ~3416 | droite 67° (3354) puis gauche 90° (3416) |
| Variante Bassa | ~3959 à ~4282 | droite 24° (3959), gauches 88° (4156) et 82° (4282) |
| Voie des stands | ~4700 à ~300 (boucle) | `pit_conc` st 5-4932, `podium` 4743, `tongue` 4778, `Pitlane_Props_BASE` 4791, `garages` 0-4936 |
| Tour de contrôle | ~276-298 | `tower_spons`, `windows`, `tower_wall` |
| Tribunes et échafaudages | ~1440-3043 | `stand`, `scaffold`, `seats`, `railing`, `gr_seats` (1808-1906), `imola_d` (grande tribune 1142-3108) |
| Zone paddock, boutiques, tentes | ~4400-4490 | `Mobile_Shops`, `GENERIC_tent`, `GENERIC_Truck_Block`, `Vehicles` (st 4535) |
| Ponts, passerelles | ~863, ~3134, ~1439-3043 | `bridges`, `track_bridges`, `bridges_sponsor` |

Constat du modèle (nœuds `Object_n`, un nœud par matériau sauf mention) : tribunes et bâtiments présents (`buildings.003` 154 k triangles, `imola_a/b/c/d`, `houses_add`), arbres en cartes BLEND (`trees_new2.001` 101 762 triangles, `trees_new2.003`, `it_pines.001` : pins en cartes, hors flore), ponts oui, véhicules oui (`Vehicles.001` 26 544 triangles, `driver_*`, `f40`), public non (aucun matériau de spectateurs).

Rôles des matériaux : route `asphalt.001`, `asphalt_dark.001`, `asph_old.001`, `groove.001` (BLEND, trace de gomme), `marbles.001` (BLEND, gommes), `redline.001`, `white_line.001`, `starts.001`, `imola_b.001` ; vibreur `curbs.001`, `curb_green.001` ; herbe `grass.001`, `green.001`, `top_ext.001` (sol lointain), `imola_a/c.001` ; sable `sand.001`, `sand_brd.001` ; mur `walls.001`, `box_wall.001`, `tower_wall.001`, `whiteconc.001`, `pit_conc.001`, `brd.001` ; pneus `tyrewall.001`, `tyres_add2.001` (BLEND) ; glissière `grail.002`, `barbed.001`, `galvanized.001` ; grillage `fences.001` (BLEND), `box_fence.001`, `grilles.001` ; béton des stands et bâtiments `buildings.003`, `buildings.001`, `garages.001`, `gstand.001`, `stand.001`, `paddock.001`, `outwalk.001` ; peinture au sol `imola_paint.001`, `numbers.001` ; végétation `trees_new2.001/.003`, `it_pines.001` ; personnages et véhicules `driver_suit/face.001`, `Pannello_Skin_00.001`, `Vehicles.001`, `f40.001` ; autre le reste (mobilier, drapeaux `Digiflag_*`, `Pitlane_Props_BASE.001`, `objects1.001/.003`, panneaux, tentes). Inventaire complet : `inventaire.tsv` (93 matériaux, 1 602 328 triangles).

Flore (contrat-flore) : essences autorisées absentes du registre = `plane_tree`, `lombardy_poplar`, `italian_cypress` (prompts 16 à 18) ; `slender_oak` et `scrub` existent. Le modèle porte déjà des cartes d'arbres (`trees_new2`, `it_pines`) : à remapper (prompt 08, `remap`). Aucune essence supplémentaire à créer.

## Défauts parqués des archives 61, 62 et 65 touchant ces outils

Voir les sections « défauts parqués » de `docs/plans/archives/61-long-beach-finition/contrat-outils.md`, `62-road-atlanta-finition` et `65-daytona-finition` (outils concernés : `place_undergrowth.py`, `build_patches.py`, buissons `alfie_bushes`, halos alpha-hash) ; rien d'autre n'est à corriger ici. Échecs préexistants : `test_undergrowth_rural.DaytonaTest.test_config` et `RuralTest.test_config` (2 sur 78).

## Règles

Toute nouveauté est pilotée par un fichier ou une clé d'Imola ; sans eux, les autres circuits donnent les mêmes octets. `obstacles.json` et `terrain.bin` ne changent jamais. Objets sans collision, derrière le premier obstacle. Textures CC0 ou générées (`SOURCES.md`), aucune marque réelle ajoutée ; attribution CC-BY du modèle conservée.
