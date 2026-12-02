# Contrat — mini-mod AC synthétique et tests

Lu par les prompts 02, 03 et 04. Coordonnées AC : mètres, Y vers le haut, plan horizontal X-Z. Le prompt 02 écrit ce contrat en code ; les prompts suivants ne changent ni la géométrie ni les valeurs attendues.

## `tools/assetto_corsa/ac_track_fixture.py`

`build_mod(root: Path, *, layouts=("",), ai="loop", unknown_keys=False, instances=False, rotation=None) -> Path` écrit un mod complet dans `root/fixture_ring/` et renvoie ce dossier. `write_kn5(path, nodes, materials, textures)` est l'inverse exact de `kn5.Kn5` (lire `kn5.py` : `Kn5` ~68, `_parse` ~96, `_node` ~133) ; le test `test_kn5_roundtrip` relit le fichier écrit avec `Kn5`.

| Élément | Géométrie |
|---|---|
| `track.kn5`, maillage `1ROAD_0` | anneau r 94 à 106, y = 0, 72 secteurs (2 triangles chacun, faces vers +Y) |
| `1KERB_0` | anneau r 106 à 107, y = 0,02, 72 secteurs |
| `1GRASS_0` | anneau r 107 à 130, y = 0, 72 secteurs |
| `1WALL_0` | 72 panneaux verticaux r = 131, y de 0 à 2 |
| `asphalt_visual` (visible, non physique) | copie de l'anneau route, matériau texturé |
| Marqueurs (nœuds vides) | `AC_TIME_0_L` (94,0,0), `AC_TIME_0_R` (106,0,0), `AC_TIME_1_L` (−94,0,0), `AC_TIME_1_R` (−106,0,0), `AC_START_0` (100·cos −10°, 0, 100·sin −10°) |
| `unknown_keys=True` | `1FOO_0` carré 4 m centré (0,0,200), `1BAR_0` carré 4 m centré (0,0,−200) ; `surfaces.ini` déclare `FOO` (FRICTION 0.6), pas `BAR` |
| `instances=True` | `deco.kn5` (maillage visible `tree`, carré 2 m) listé deux fois dans `models*.ini` : POSITION `0,0,0` puis `500,0,0` |
| `rotation="0,90,0"` | ajoute `ROTATION=0,90,0` à l'entrée `deco.kn5` (ou `track.kn5` sans instances) |

- Texture : un PNG 4×4 opaque intégré au KN5, référencé par le matériau de `asphalt_visual` et de `tree`.
- `surfaces.ini` : `ROAD` 0.98, `KERB` 0.96, `GRASS` 0.72 (+ `FOO` 0.6 si demandé). `ui/<layout>/ui_track.json` : `{"name": "Fixture Ring", "author": "tests"}`.
- `layouts=("",)` : `data/`, `ai/`, `models.ini` à la racine. `("gp", "short")` : un dossier par layout, `models_gp.ini`, `models_short.ini`.
- `ai="loop"` : `ai/fast_lane.ai`, 360 points r = 100, θ = 2πk/360 croissant, point (100 cos θ, 0, 100 sin θ). `ai="arc"` : θ de 0 à 270° (181 points), donc spéciale. `ai=None` : aucun `.ai`. Format : en-tête `<iiii>` (version 7, nombre de points, 0, 0), puis par point `<fff f i>` (position, distance cumulée, indice), pas de 20 octets.
- `write_axis_csv(path)` écrit les 360 points de la boucle, une ligne `x,y,z`.

## `tools/assetto_corsa/test_import_ac_track.py` (unittest)

Chaque test construit le mod dans un `TemporaryDirectory`, lance `sys.executable -I import_ac_track.py <mod> --output <tmp>/out --report <tmp>/report.json` (+ options) et lit les sorties. Tolérances écrites ici, pas ailleurs.

| Test | Attendu |
|---|---|
| `test_loop_timing` | `stage.json` : `startStationMeters` = 35 ± 0,5 ; `finish − start` = 628,3 ± 2 ; un passage à `start` + 314,2 ± 3 ; `report.mode` = `loop` |
| `test_point_to_point` | `ai="arc"` : `report.mode` = `point-to-point`, `finish − start` = 314,2 ± 3, aucun passage |
| `test_contact_faces` | `report.contactFaces` : `Asphalt` ≥ 144, `Curb` = 144, `Grass` ≥ 144 ; `terrain.bin` existe |
| `test_walls` | `obstacles.json` : au moins 36 boîtes, centres à 129–133 m de l'axe vertical |
| `test_unknown_keys` | `unknownSurfaceKeys` = `{"FOO": 0.6}`, `droppedMeshKeys` = `["BAR"]`, un avertissement contient `FOO`, un autre `BAR` |
| `test_instances` | GLB visuel : deux nœuds dont le maillage s'appelle `tree…` ; centres de leurs bornes `POSITION` distants de 500 ± 0,01 |
| `test_rotation_warning` | un avertissement contient `ROTATION` et `deco.kn5` |
| `test_layouts` | `("gp","short")` sans `--layout` : code ≠ 0, sortie contenant `gp` et `short` ; `--list-layouts` les affiche ; `--layout short` réussit |
| `test_missing_ai` | `ai=None` : code ≠ 0, sortie contenant `--axis` ; avec `--axis` (CSV de `write_axis_csv`) : réussit, même longueur à ± 2 m |
| `test_report_schema` | clés du [contrat-rapport.md](contrat-rapport.md) toutes présentes ; `visualBytes` = taille du GLB |
| `test_kn5_roundtrip` | `Kn5` relit noms, positions et indices écrits |
