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
