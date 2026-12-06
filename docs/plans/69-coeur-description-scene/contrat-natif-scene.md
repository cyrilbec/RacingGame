# Contrat — exports de description (API C version 15)

Lu par les prompts 05 et 07.

- `RG_API_VERSION` 14 → 15 (`src/RacingGame.Host.Native/include/rg_host.h` ~15). La v14 vient du plan 68, intégré avant : se rebaser sur la branche de campagne avant de commencer. Mettre à jour les attentes de version (`NativeHostScenarios.Api2.cs` ~588, test Unreal `RoadApiTest.cpp` ~12).
- Exports sans hôte (pas de `rg_host_create`, pas de verrou du dossier utilisateur, utilisables pendant qu'un jeu tourne) :
  - `int rg_content_describe_stage(const char* content_dir, const char* stage_id, rg_blob* out)`
  - `int rg_content_describe_vehicle(const char* content_dir, const char* vehicle_id, rg_blob* out)`
  - `void rg_content_free(rg_blob* blob)`
  - `typedef struct rg_blob { const uint8_t* data; int32_t length; } rg_blob;` : JSON UTF-8 sans BOM, mémoire allouée par la DLL (`NativeMemory.Alloc`), libérée par `rg_content_free`.
  - Codes de retour et `rg_last_error` : ceux de l'API existante (`ExportErrors.Fail`).
- JSON : `System.Text.Json` par contexte généré (AOT), noms en camelCase. Racine piste : `{ "version": 1, "families": { "<matériau>": "<famille>" }, "look": {…}, "underpasses": [...], "grass": {…}, "plants": [...], "trackside": [...], "ribbons": [...] }`. Racine véhicule : `{ "version": 1, "driverEye": [x,y,z], "steeringPivot": [x,y,z], "wheelNodes": [...], "groups": {...}, "paintRoles": {...} }`. Positions en mètres ISO.
- `rg_vehicle_visual_info` (bloc `VehicleVisualBlock`) gagne `driver_eye[3]` et `steering_pivot[3]` en fin de structure, en mètres et dans le repère Unreal (conversion par `EngineCoordinates`, comme les autres champs du bloc).
- Scénario : « natif : description de scène » (JSON de Sebring et de la Porsche 992 Cup relus et comparés à `StageSceneDescription` et `VehicleSceneDescription`, libération sans fuite).
- Python : `tools/unreal/rg_scene.py`, fonctions `describe_stage(stage_id)` et `describe_vehicle(vehicle_id)` ; DLL cherchée dans `artifacts/native/bin` (sortie de `tools/native/publish-host.ps1`). Repli si ctypes échoue dans l'éditeur : `rg_bench --describe-stage <id> <fichier>` et `--describe-vehicle`, même JSON.

## Ajouts du prompt 07 (JSON véhicule étendu)

- Racine véhicule, champs ajoutés (version du JSON inchangée à 1 : ajouts seuls, aucun champ modifié) : `"targetDimensions": [largeur, hauteur, longueur]`, `"steeringWheelGroup": "<chemin>"`, `"nodes": [{ "path", "placed", "x": [x,y,z], "y": [x,y,z], "z": [x,y,z], "origin": [x,y,z] }]`.
- Repère : `driverEye` et `steeringPivot` restent en mètres ISO. `targetDimensions` et `nodes` sont en mètres **sans changement de repère** : valeurs de `model.tscn`, repère Godot du parent du nœud (repère glTF sous `Asset`), `x`, `y`, `z` = images des axes (colonnes de `Transform3D`), `origin` = position locale. Le client Unreal applique ses propres conversions (ToModel, Axes de RacingCarPawn et RacingCarWipers), qui ne changent pas.
- `rg_host.h` et `rg_vehicle_visual_info` inchangés (432 octets) ; API C toujours 15 ; en-tête régénéré inchangé. Le JSON n'est lu qu'à la demande (`rg_content_describe_vehicle`).
- Scénario « natif : description de scène » : compare aussi `targetDimensions`, `steeringWheelGroup` et chaque nœud (bits) à `VehicleSceneDescription`.
- Lecture côté Unreal (prompt 07) : le C++ ne lit plus aucun .tscn ; il lit ce JSON (à ajouter au chargeur de RacingHostApi, `rg_content_free` après lecture, parseur JSON d'Unreal) et remplit les structures qui remplacent FScene et FXform (axes X, Y, Z, origine, bPlaced). Correspondance :

| RacingTscn | JSON |
|---|---|
| FScene::Dimensions (Z = longueur, facteur Dimensions.Z * 100 / AllBox.X) | `targetDimensions` (largeur, hauteur, longueur) |
| FScene::SteeringWheelGroup | `steeringWheelGroup` |
| FScene::Nodes[chemin] (FXform : X, Y, Z, O, bPlaced) | `nodes[]` : `path`, `x`, `y`, `z`, `origin`, `placed` ; mêmes chemins (« DriverEye », « Asset/Body/WiperPivot », « …/WiperPivot/Axis ») |
| Position(Path) (nœud absent ou sans position : nul) | `nodes` où `placed` est vrai |
| œil `DriverEye` | `driverEye` (ISO) ou le nœud `DriverEye` ; au choix, un seul chemin |

Lecteurs à adapter : RacingCarPawn.cpp (ReadNormalizedScene ~58, BuildCar ~360-410 : facteur, volant, œil, pivots de roue ; AttachSteeringWheel ~439 : axes du pivot `SteeringWheel`), RacingCarWipers.cpp (ReadGeometry ~47 : pivots de roue, marqueurs et enfants `Axis`, moteur cherché par nom de feuille sur tous les nœuds ; Create ~144 : `Marker->Linear(Axis->X)`). Le repère des nœuds est celui du fichier (Godot, parent) : les conversions existantes ne changent pas. Cette lecture se fait une fois par véhicule, pas à l'image. Remplace aussi le chemin `model.tscn` (ModelScenePath) : plus utilisé si le véhicule n'est plus lu par fichier.
