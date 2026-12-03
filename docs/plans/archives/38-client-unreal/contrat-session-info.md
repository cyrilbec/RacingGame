# Contrat — informations de session à plat

Lu par les prompts 03, 08, 09. Mise à plat de `SessionInfo` (`src/RacingGame.Host/SessionInfo.cs`) pour `rg_host_session_info`. Ajouté à `rg_host.h` (écrit à la main ; types vecteurs `rg_vec3`, `rg_quat` de `rg_frame_view.h`).

```c
typedef struct rg_wheel_nodes { const char* name[4]; } rg_wheel_nodes;   /* ordre AvG, AvD, ArG, ArD ; NULL si absent */

typedef struct rg_vehicle_info {
    const char* id;
    const char* display_name;
    const char* model;               /* VehicleVisualInfo.Model, tel quel */
    rg_wheel_nodes wheels;           /* nœuds de roue du modèle (VisualNodesInfo) */
    rg_wheel_nodes brakes;           /* nœuds d'étrier ou de disque fixes ; NULL si absent */
    const char* steering_wheel;      /* nœud du volant ; NULL si absent */
    rg_vec3 spawn_position;          /* SpawnInfo, repère du moteur (HostEngine) */
    rg_quat spawn_rotation;
    float wheel_radius_m;            /* VehicleDynamicsInfo.WheelRadiusMeters */
    float front_track_m, rear_track_m;
    float front_axle_offset_m, rear_axle_offset_m;
} rg_vehicle_info;

typedef struct rg_stage_info {
    const char* id;
    float road_length_m, start_station_m, finish_station_m;
    int32_t checkpoint_count;
    const float* checkpoint_stations_m;
} rg_stage_info;

typedef struct rg_session_info {
    uint32_t struct_size;            /* sizeof(rg_session_info) */
    rg_vehicle_info vehicle;
    rg_stage_info stage;
    int32_t opponent_count;
    const rg_vehicle_info* opponents;
} rg_session_info;
```

- Noms de nœuds : ceux que le client Godot cherche dans le modèle. Le prompt lit `VehicleVisualInfo` et `VisualNodesInfo` et prend les champs équivalents. Un nom introuvable dans ces records reste `NULL` (noté au compte rendu), il n'est pas inventé.
- Mémoire : un seul bloc `NativeMemory.Alloc` par poignée, construit au premier appel (structures, puis chaînes UTF-8 et tableaux à la suite), libéré par `rg_host_destroy`. Les appels suivants rendent le même pointeur.
- Côté C# : structs miroirs `Rg*Info` (`StructLayout Sequential`, `byte*` pour les chaînes) dans `SessionInfoBlock.cs` ; `Vector3` et `Quaternion` de `System.Numerics` pour `rg_vec3` et `rg_quat`.
- Valeurs de contrôle (scénario « natif : informations de session », Porsche 992 Cup sur Imola) : chaque champ numérique égal au champ C# d'origine au bit près ; chaînes égales après décodage ; `checkpoint_count` = `CheckpointStations.Count`.
