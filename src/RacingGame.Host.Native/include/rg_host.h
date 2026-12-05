/*
 * API C de l'hote RacingGame.
 * Tous les appels d'une poignee viennent d'un meme thread (celui du moteur), sauf rg_last_error (thread appelant).
 * Le rappel `log` est appele depuis le thread qui journalise, pas seulement celui du moteur : il doit etre reentrant.
 * Chaines : UTF-8 terminees par 0.
 */
#ifndef RG_HOST_H
#define RG_HOST_H

#include <stdint.h>
#include "rg_keys.h"

#include "rg_frame_view.h"

#define RG_API_VERSION 2

#define RG_EVENT_ACTION            0
#define RG_EVENT_NOTICE            1
#define RG_EVENT_COCKPIT           2
#define RG_EVENT_SIMULATION_FAULT  3
#define RG_EVENT_QUIT_REQUESTED    4

#define RG_PAUSE_RUNNING           0
#define RG_PAUSE_PAUSED            1
#define RG_PAUSE_RESUMING          2
#define RG_PAUSE_IN_LAUNCHER       3

#define RG_POINTER_MOVE            0
#define RG_POINTER_WHEEL           1
#define RG_POINTER_SECONDARY_DOWN  2
#define RG_POINTER_SECONDARY_UP    3
#define RG_POINTER_MIDDLE_DOWN     4
#define RG_POINTER_MIDDLE_UP       5

#define RG_QUALITY_LOW             0
#define RG_QUALITY_MEDIUM          1
#define RG_QUALITY_HIGH            2
#define RG_QUALITY_ULTRA           3

#define RG_DISPLAY_WINDOWED        0
#define RG_DISPLAY_FULLSCREEN      1

#define RG_E_ARGUMENT (-1)
#define RG_E_STATE    (-2)
#define RG_E_DATA     (-3)
#define RG_E_INTERNAL (-4)

#ifdef _WIN32
#  define RG_API __declspec(dllimport)
#else
#  define RG_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

typedef struct rg_host rg_host;

typedef struct rg_host_options {
    uint32_t struct_size;            /* sizeof(rg_host_options) = 104 ; autre valeur -> RG_E_ARGUMENT */
    const char* content_root;        /* requis */
    const char* user_data_dir;       /* NULL -> dossier du moteur (HostPaths.UserDataDirectory(engine)) */
    const char* vehicle_id;          /* NULL avec stage_id NULL -> requete de session ; ex. "porsche_992_gt3_cup" */
    const char* stage_id;            /* ex. "imola_2024" */
    const char* replay_path;         /* NULL = celui de la requete, sinon conduite ; non NULL : prioritaire */
    void* window_handle;             /* HWND ; NULL = sans peripherique exclusif */
    uint8_t engine;                  /* HostEngine : 0 Godot, 1 Unreal, 2 Unity */
    uint8_t audio;                   /* 0 aucun, 1 FMOD */
    uint8_t focused;                 /* 0 ou 1 */
    uint8_t owns_user_data;          /* 1 = verrou du dossier pris par l'hote (deja tenu -> RG_E_STATE) */
    int32_t (*is_key_down)(int32_t key_code, void* user);               /* NULL = aucune touche */
    void (*log)(int32_t level, const char* message_utf8, void* user);   /* NULL = rien ; level = HostLogLevel (0 info, 1 warning, 2 error) */
    void* user;
    const char* session_path;        /* requete de session ; NULL -> derniere partie si vehicle_id et stage_id sont NULL */
    const char* link_name;           /* tube du launcher ; NULL = partie non liee */
} rg_host_options;

RG_API int32_t rg_api_version(void);
RG_API int32_t rg_frame_view_size(void);
RG_API int32_t rg_host_create(const rg_host_options* o, rg_host** out);
RG_API int32_t rg_host_start(rg_host* h);
typedef struct rg_wheel_nodes { const char* name[4]; } rg_wheel_nodes;   /* ordre AvG, AvD, ArG, ArD ; NULL si absent */

typedef struct rg_vehicle_info {
    const char* id;
    const char* display_name;
    const char* model;               /* VehicleVisualInfo.Model, tel quel */
    rg_wheel_nodes wheels;           /* noeuds de roue du modele (WheelFrontLeft... sous la racine) */
    rg_wheel_nodes brakes;           /* noeuds d'etrier ou de disque fixes ; NULL si absent (aucun dans le contrat de l'hote) */
    const char* steering_wheel;      /* noeud du volant ; NULL si absent */
    rg_vec3 spawn_position;          /* SpawnInfo, repere du moteur (HostEngine) */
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

/* Tailles relevees par le scenario « natif : informations de session » (miroirs C#, plateforme 64 bits). */
#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_vehicle_info) == 144, "rg_vehicle_info");
static_assert(sizeof(rg_session_info) == 200, "rg_session_info");
#  else
_Static_assert(sizeof(rg_vehicle_info) == 144, "rg_vehicle_info");
_Static_assert(sizeof(rg_session_info) == 200, "rg_session_info");
#  endif
#endif

RG_API int32_t rg_host_tick(rg_host* h, double real_dt, rg_frame_view* view);
RG_API int32_t rg_host_notify_key(rg_host* h, int32_t key_code);
RG_API int32_t rg_host_set_focused(rg_host* h, int32_t focused);
RG_API int32_t rg_host_send_action(rg_host* h, int32_t action);
RG_API int32_t rg_host_next_event(rg_host* h, rg_host_event* out); /* 1 = evenement sorti, 0 = file vide */
RG_API int32_t rg_host_session_info(rg_host* h, const rg_session_info** out); /* meme pointeur a chaque appel, valable jusqu'a rg_host_destroy */
RG_API void rg_host_destroy(rg_host* h);                           /* NULL accepte */
RG_API int32_t rg_diag_solver_hash(const char* content_root, const char* vehicle_id, const char* stage_id, int32_t steps, uint64_t* out); /* diagnostic : empreinte du solveur */
RG_API int32_t rg_session_resolve(const rg_host_options* o, char* vehicle_id, int32_t vehicle_capacity,
                                  char* stage_id, int32_t stage_capacity);   /* sans hote, sans verrou, sans thread */
RG_API int32_t rg_host_notify_pointer(rg_host* h, int32_t kind, float x, float y);   /* kind = RG_POINTER_* */
RG_API int32_t rg_host_render_quality(rg_host* h);   /* RG_QUALITY_*, 0 a 3 ; negatif = erreur */
RG_API int32_t rg_host_display_mode(rg_host* h);     /* RG_DISPLAY_* ; negatif = erreur */
/* Repere de route a une station (m). center : centre de la route, repere du moteur (Unreal : cm).
   forward : direction horizontale unitaire. Station hors bornes : calee sur la premiere ou la derniere section. */
RG_API int32_t rg_host_road_frame(rg_host* h, float station_m, rg_vec3* center, rg_vec3* forward);
RG_API int32_t rg_last_error(char* buffer, int32_t capacity);

#ifdef __cplusplus
}
#endif

#endif
