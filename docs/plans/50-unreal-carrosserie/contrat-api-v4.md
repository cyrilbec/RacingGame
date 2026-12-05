# Contrat — API C version 4 : visuel du véhicule

Base : API version 3 du plan 49 (`docs/plans/archives/49-unreal-route-mouillee/contrat-api.md`), déjà fusionnée sur `main`. Si le plan 49 n'est pas fusionné : `Bloqué (API version 3 absente)`.

## En-tête `rg_host.h`

`RG_API_VERSION` = 4. Structures (après `rg_skid_point`) :

```c
typedef struct rg_wiper_blade_info {
    const char* node;                /* WiperBladeInfo.Node */
    const char* pivot_marker;
    float sweep_angle_deg, rest_angle_deg, phase_deg, radius_m;
} rg_wiper_blade_info;

typedef struct rg_display_info {     /* DashboardDisplayInfo ; node NULL = absent */
    const char* node;
    int32_t width_px, height_px;
    float uv_origin[2], uv_size[2];
    int32_t uv_transposed;
    const char* layout;
    int32_t page_count;
    const char* const* pages;
    const char* first_page;          /* NULL si absent */
} rg_display_info;

typedef struct rg_vehicle_visual_info {
    uint32_t struct_size;            /* sizeof, rempli par l'hôte */
    float imported_wheel_radius_m, imported_front_wheel_radius_m;
    const char* harness;             /* VisualNodesInfo ; NULL si absent */
    const char* window_net;
    const char* center_mirror;
    const char* windshield;
    const char* rear_camera_screen;
    int32_t side_mirror_count;
    const char* const* side_mirrors;
    int32_t cabin_count;
    const char* const* cabin;
    int32_t center_mirror_is_camera;
    float center_mirror_yaw_deg, center_mirror_pitch_deg;
    int32_t damage_zone_count;
    const char* const* damage_zone_names;   /* ordre de l'énumération, = indices de rg_damage_view */
    int32_t wiper_count;                     /* 0 = pas de balais */
    const rg_wiper_blade_info* wipers;
    const char* wiper_motor_marker;
    rg_display_info dashboard;
    rg_display_info lap_timer;
    const char* rain_light_node;
    int32_t rain_light_blink;
    float rain_light_hz;
} rg_vehicle_visual_info;

/* vehicle : 0 = joueur, 1..opponent_count = adversaires (ordre de rg_session_info.opponents).
   Même pointeur à chaque appel, valable jusqu'à rg_host_destroy. Hors bornes : RG_E_ARGUMENT. */
RG_API int32_t rg_host_vehicle_visual(rg_host* h, int32_t vehicle, const rg_vehicle_visual_info** out);
```

Tailles (plateforme 64 bits) relevées par le scénario puis figées par `static_assert` dans l'en-tête, comme pour `rg_session_info` (l.114-123).

## Côté C#

- Miroirs `RgWiperBladeInfo`, `RgDisplayInfo`, `RgVehicleVisualInfo` et bloc natif construit une fois par véhicule (modèle : `SessionInfoBlock.cs`, chaînes UTF-8 en mémoire native, libérées au `Dispose`). Source : `VehicleInfo.Visual` du joueur et de `SessionInfo.Opponents`.
- 22 exports. `ApiVersionValue` = 4.

## Scénario « natif : visuel du véhicule »

`Run("natif : visuel du véhicule (rg_host_vehicle_visual = VehicleVisualInfo, chaînes et nombres au bit près)", NativeHostScenarios.VerifyVehicleVisual);` Porsche 992 Cup sur Imola : chaque champ égal à `Info.Vehicle.Visual` (chaînes égales, NULL ↔ null, flottants au bit près, listes de même longueur et de même contenu) ; deuxième appel, même pointeur ; `vehicle` = 1 sans adversaire → `-1` ; `out` NULL → `-1`. Contrôle des exports : 22 exports, 22 déclarations ; constantes : `("RG_API_VERSION", 4)`.

## Liaison Unreal

Pointeur `VehicleVisual` dans `FRacingHostApi` ; `const rg_vehicle_visual_info* URacingHostSubsystem::GetVehicleVisual(int32 Vehicle) const` (nullptr si erreur, journalisée une fois).
