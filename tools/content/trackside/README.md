# Bord de piste

Vibreurs à dents et objets de bord (pneus, glissières, poteaux) d'un lot de circuit. Contrats : [contrat-profil](../../../docs/plans/archives/58-details-bord-piste/contrat-profil.md), [contrat-glb](../../../docs/plans/archives/58-details-bord-piste/contrat-glb.md), [contrat-objets](../../../docs/plans/archives/58-details-bord-piste/contrat-objets.md).

## Commandes

| Commande | Rôle |
|---|---|
| `python -I tools/content/trackside/build_kerbs.py --stage content/stages/<id> --lot tools/content/trackside/lots/<id>.json [--frames <road_frames.json>]` | Relève les bandes de vibreurs et écrit `content/stages/<id>/kerbs.json`. Lit le GLB d'origine. |
| `./tools/content/build-trackside.ps1 -Stage <id> [-SkipGodot] [-Restore]` | Ramène le GLB à son état d'origine, applique le lot (vibreurs, objets, retraits), puis recuit `TEXCOORD_1` (`bake-road-uv.ps1`). `-Restore` annule seulement. Sans lot : code 0, rien de modifié. |
| `python -I tools/content/trackside/build_trackside.py --stage content/stages/<id> --lot <lot> --frames <road_frames.json> [--restore]` | Étape du précédent : modifications du GLB. |
| `python -I tools/content/trackside/place_objects.py` | Placement des objets (appelé par `build_trackside.py`) : écrit `trackside.json`. |
| `python -I tools/content/trackside/replace_building.py` | Remplacement d'un bâtiment d'origine par un objet de la bibliothèque (clé `buildings` du lot, appelé par `build_trackside.py`) : retire les triangles des matériaux du bâtiment, ajoute l'instance à `trackside.json`. Relevé : `buildings/<objet>.footprint.json` (`centerXZ`, `placeY`). |
| `python -I tools/content/trackside/add_hotel_palms.py --stage content/stages/<id> [--id hotel_t7]` | Ajoute des `washingtonia` et `sabal` devant l'entrée de l'hôtel à `vegetation.json` (lignes `"origin"` remplacées à chaque relance, arbres d'origine inchangés). |
| `python -I tools/content/trackside/build_slabs.py --stage content/stages/<id> --frames <road_frames.json>` | Relevé des joints de dalles béton (`ac_ml_7/11/19/28`) : écrit `slabs.json` et les rubans `joint` de `ribbons.json` (graine 20261205). Lit le GLB d'origine, jamais modifié. |
| `python -I tools/content/trackside/build_patches.py --stage content/stages/<id> --frames <road_frames.json>` | Réparations d'enrobé (`patch`), taches d'huile des stands (`stain`) et champ `road` de tous les rubans de `ribbons.json` (graine 20261206). À lancer après `build_slabs.py`. |
| `python -I tools/content/trackside/build_marks.py --stage content/stages/<id> --frames <road_frames.json>` | Traces de freinage, gomme sur la trajectoire et traces de sortie (`skid`, graine 20261205) déduites de la courbure de l'axe ; remplace seulement les `skid`. À lancer avant ou après `build_patches.py`. |
| `python -I tools/content/trackside/place_undergrowth.py --stage content/stages/<id> [--frames <road_frames.json>]` | Sous-bois et horizon : palmiers nains et buissons autour des arbres et au pied des clôtures, pins en lisière, anneau d'arbres lointains (imposteurs, au-delà de 820 m de l'axe) ajoutés à `vegetation.json` (lignes `"origin": "undergrowth"` remplacées à chaque relance, arbres d'origine inchangés). Rejets comme `place_dressing.py` (bord, sol en dur, toit, derrière le premier obstacle) et couronne à moins de `clearanceM` de l'axe. Déterministe (graine fixe). |
| `python -I tools/content/trackside/place_dressing.py --stage content/stages/<id> [--config dressing/<id>.json] [--frames <road_frames.json>]` | Habillage (camping en grappes, panneaux de freinage 300/200/100, postes de commissaires, mâts d'éclairage, écrans, terrasse de l'hôtel) : lit `dressing/<id>.json` et écrit `content/stages/<id>/dressing.json` (schéma de `trackside.json`, chargé par `TracksideField`). Rejets : moins de 4 m du bord, sol en dur ou absent, sous un toit, moins de 1,5 m d'un autre objet, devant le premier obstacle (sauf panneaux). Déterministe (graines par zone). Test : `test_place_dressing.py`. |
| `python -I tools/content/trackside/inventory_glb.py --stage content/stages/<id> --output <inventaire.tsv>` | Inventaire par matériau du GLB d'origine (images, composantes, boîte, station et distance à l'axe), écrit hors git ; lecture seule. Colonnes : [contrat-outils du plan 61](../../../docs/plans/61-long-beach-finition/contrat-outils.md). |
| `./tools/content/blender/trackside/build-trackside-library.ps1` | Génère `content/trackside/` (GLB et textures procéduraux, 5 s). |

Les tests unitaires sont `test_build_kerbs.py`, `test_build_slabs.py`, `test_glb_edit.py`, `test_place_objects.py`, `test_replace_building.py` et `test_hotel_t7.py`, lancés par `python -I`.

`-Store` n'est jamais utilisé depuis un worktree. Le réimport complet d'un circuit enchaîne ces étapes (`import-ac-track.ps1 -Recipe <id>`, étape `bord`).

## Formats

- Lot `lots/<id>.json` : `stage`, `stationStart`, `stationEnd` (m, vibreurs), `pitchMeters`, `heightMeters`, `kerbs` (`material`, `teethV` ou `null`, `plainV` ; absent : aucun vibreur) et `objects` (`stationStart`, `stationEnd`, `families` image -> famille ; absent : aucun objet) et `buildings` (liste de `asset`, `materials`, `station`, `radiusMeters` ; absent : bâtiments d'origine) ([contrat-lot](../../../docs/plans/archives/60-sebring-finition/contrat-lot.md)).
- `content/stages/<id>/kerbs.json` : `schemaVersion` 1 et `strips`, chaque bande avec `id`, `halfWidthMeters`, `pitchMeters`, `heightMeters`, `phaseMeters` et `points` ([contrat-profil](../../../docs/plans/archives/58-details-bord-piste/contrat-profil.md)).
- `content/stages/<id>/trackside.json` : instances (`asset`, position, `yawDeg`) par famille ([contrat-objets](../../../docs/plans/archives/58-details-bord-piste/contrat-objets.md)).
- Bibliothèque `content/trackside/` : `assets.json` (clé facultative `lodMeters` : fin du LOD0 et du LOD1 de l'objet, lue par `TracksideField`) et un dossier par objet ; un matériau nommé `<objet>_<nom>` reçoit `<objet>_<nom>_albedo.png`, `_n.png` et `_r.png` ; sources et licences dans [SOURCES.md](../../../content/trackside/SOURCES.md).
