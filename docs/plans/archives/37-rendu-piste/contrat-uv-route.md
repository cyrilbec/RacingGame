# Contrat — coordonnées de route dans le GLB

Lu par les prompts 04, 05 et 06. Unités : mètres. Décalage positif à gauche du sens de la route, comme `RoadAlignment.Project` (`src/RacingGame.Physics/Track/RoadAlignment.cs`, lignes ~62-107).

## 1. Repères exportés par C# (prompt 04)

- Commande : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --road-frames <id du circuit> <sortie.json>`. Option lue dans `HeadlessOptions.cs`, comme `--build-rubber-map` (ligne ~12). Chargement du circuit comme `RubberBaselineTool.cs`.
- Le JSON (`road_frames.json`) contient :
  - `version` : 1 ;
  - `stage` : id ;
  - `roadLengthMeters` : L ;
  - `closed` : bool ;
  - `halfWidthMeters` : demi-largeur de la grille de gomme, ou à défaut la demi-largeur de route du circuit ;
  - `glbToIso` : 16 réels, matrice 4×4 en ligne, qui envoie une position de la scène GLB (après les transformations des nœuds) vers le repère ISO de Physics. Elle se compose ainsi : inverse de la transformation du nœud décor posée par `StageCatalog.LoadVisual` (`src/RacingGame.Client/Track/StageCatalog.cs`, ~17 ; identité s'il n'y en a pas), puis conversion moteur → ISO, inverse de celle de l'hôte (`SessionInfoBuilder`, positions converties) ;
  - `frames` : `[[station, x, y, z], …]` de `RoadAlignment.Frames`, en ISO, dans l'ordre ;
  - `checks` : 200 lignes `[x, y, z, station, offset]`.
- Points de contrôle :
  - graine 37 ;
  - station uniforme dans [0, L) ;
  - décalage uniforme dans [−(h+3), h+3], avec h la demi-largeur ;
  - le point vaut centre + gauche·décalage, plus un bruit de ±0,5 m le long de la route ;
  - `station` et `offset` attendus = `RoadAlignment.Project(point.XY)`.

## 2. Projection Python (`tools/road_uv/road_projection.py`)

- `project(points_iso: ndarray[n,3], frames) -> (station[n], offset[n], dist[n])`. C'est exactement `Check(i)` de `RoadAlignment.Project`, sur tous les segments `i`, `i+1`, en gardant le plus proche (égalité : premier segment rencontré) :
  - `t = clamp(dot(p − a, d) / |d|², 0, 1)` avec `d = b − a` ;
  - `e = p − (a + d·t)` ;
  - `station = lerp(sa, sb, t)` ;
  - `offset = copysign(|e|, d.x·e.y − d.y·e.x)`.
- Plan XY seulement.
- Accélération : grille 2D de 16 m. Un segment est inscrit dans chaque case à moins de `h + 1 + 16` m. Les points sans segment candidat sont hors route.
- numpy ; Sebring en 5 min au plus.
- `road_height(station)` : interpolation linéaire de `z` entre les repères.
- Test unittest `tools/road_uv/test_road_projection.py` : avec `road_frames.json` d'Imola (produit par le test via la commande C#, ou fixture déposée dans `tools/road_uv/fixtures/`), les 200 `checks` sont retrouvés à 1 mm près.

## 3. Cuisson (`tools/road_uv/bake_road_uv.py`, prompt 05)

- Commande : `python -I tools/road_uv/bake_road_uv.py --glb <glb> --frames <road_frames.json> --materials <road_materials.json>`.
- Écriture dans `<glb>.tmp`, puis remplacement. Idempotente : un `TEXCOORD_1` existant est remplacé.
- Lecture et écriture GLB minimales : en-tête, chunk JSON et chunk BIN (`mmap`). Accesseurs flottants et indices (5121, 5123, 5125), `byteStride` respecté. Matrices monde des nœuds (`matrix` ou TRS). Les nouvelles données sont ajoutées à la fin du BIN, alignées sur 4 octets ; les anciennes restent.
- Refus (code 2) : un matériau qui utilise déjà `texCoord: 1` donne le message `TEXCOORD_1 déjà utilisé par <matériau>`.
- Maillage référencé par plusieurs nœuds : ignoré, et noté dans les avertissements.
- Sommet sur la route : `dist ≤ h + 1` et `|z_iso − road_height(station)| ≤ 1,5`.
  - `TEXCOORD_1` (float32 VEC2) = `(station, offset)` ;
  - sinon sentinelle `(−1, 1000)`. Un shader teste `uv2.y < 500`.
- Primitive reçue : seulement si elle compte au moins un sommet sur la route.
- Couture (circuit fermé) : pour un triangle dont les trois sommets sont valides et `max(s) − min(s) > L/2`, dupliquer ses trois sommets (tous les attributs, nouveaux accesseurs, nouvel accesseur d'indices) et ajouter L aux stations < L/2. Les shaders font `mod(s, L)` par cellule.
- Matériau :
  - `n` = sommets ;
  - `onRoad` = part sur la route ;
  - `up` = part, parmi les sommets sur la route, dont la normale ISO a `z ≥ 0,7` ;
  - `kind = "road"` si `onRoad ≥ 0,5` et `up ≥ 0,8` ;
  - `"kerb"` si `onRoad ≥ 0,5` et son nom vérifie `(?i)kerb|curb|cordol|vibr|rumble`, avec `up ≥ 0,6` au lieu de 0,8 (les flancs inclinés du profil de vibreur baissent `up` : Imola `curbs.001` = 0,756) ;
  - sinon absent.
- `road_materials.json` : `{ "version": 1, "glb": "<nom>", "roadLengthMeters": L, "materials": [ { "name", "kind", "vertices", "onRoad", "up" } ] }`, trié par nom, dans le dossier du circuit (`src/RacingGame.Client/stages/<id>/`). Ce fichier est versionné.

## 4. Commande unique (`tools/bake-road-uv.ps1 -Stage <id>`)

1. `--road-frames` vers `artifacts/road-uv/<id>/road_frames.json`.
2. Cuisson du GLB indiqué par `stage.json` du circuit.
3. Réimport Godot ciblé, comme `tools/assetto_corsa/import-ac-track.ps1` (plan 34).

Code de retour non nul au premier échec ; résumé en 5 lignes au plus (matériaux route et vibreur, sommets, durée).

## 5. Lecture côté client (prompt 06)

- Godot importe `TEXCOORD_1` en `UV2`.
- `StageMaterials.ApplyRoad` lit `road_materials.json`, s'il existe, après `ApplySoil` et `ApplyGrass`.
- Matériau `road` ou `kerb` :
  - `AcMultilayer` : uniforme `road_state = true` ;
  - autre matériau : remplacé par `RoadSurface.gdshader`, qui reprend la texture d'albedo, la normale, la rugosité, l'échelle UV et la couleur.
- Fichier absent, ou aucun matériau reconnu : `RubberOverlay` reste comme aujourd'hui.
- Contrôle numérique (`--debug coordonnees`) : pour 500 sommets de surfaces `road`, on compare l'abscisse UV2 à celle du sommet le plus proche de `StageInfo.OverlayMesh` (à moins de 0,5 m), modulo L. Le contrôle affiche `ROADUV ecart p95=<x> m n=<k>` et exige `p95 ≤ 0,15` ; sinon, la compression UV de Godot ou `glbToIso` est en cause.
