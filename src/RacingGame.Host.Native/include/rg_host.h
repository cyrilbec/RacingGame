/*
 * API C de l'hote RacingGame (plan 38, contrat-api-c.md).
 * Tous les appels d'une poignee viennent d'un meme thread (celui du moteur), sauf rg_last_error (thread appelant).
 * Le rappel `log` est appele depuis le thread qui journalise, pas seulement celui du moteur : il doit etre reentrant.
 * Chaines : UTF-8 terminees par 0.
 */
#ifndef RG_HOST_H
#define RG_HOST_H

#include <stdint.h>
#include "rg_keys.h"

#if defined(__has_include)
#  if __has_include("rg_frame_view.h")
#    include "rg_frame_view.h"
#    define RG_HAS_FRAME_VIEW_HEADER 1
#  endif
#endif
#ifndef RG_HAS_FRAME_VIEW_HEADER
/* Provisoire : a retirer quand rg_frame_view.h est genere (prompt 04). */
typedef struct rg_frame_view rg_frame_view;
typedef struct rg_host_event rg_host_event;
#endif

#define RG_API_VERSION 1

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
    uint32_t struct_size;            /* sizeof(rg_host_options) ; autre valeur -> RG_E_ARGUMENT */
    const char* content_root;        /* requis */
    const char* user_data_dir;       /* NULL -> dossier Godot (reglages partages) */
    const char* vehicle_id;          /* requis, ex. "porsche_992_gt3_cup" */
    const char* stage_id;            /* requis, ex. "imola_2024" */
    const char* replay_path;         /* NULL = conduite */
    void* window_handle;             /* HWND ; NULL = sans peripherique exclusif */
    uint8_t engine;                  /* HostEngine : 0 Godot, 1 Unreal, 2 Unity */
    uint8_t audio;                   /* 0 aucun, 1 FMOD */
    uint8_t focused;                 /* 0 ou 1 */
    uint8_t reserved0;
    int32_t (*is_key_down)(int32_t key_code, void* user);               /* NULL = aucune touche */
    void (*log)(int32_t level, const char* message_utf8, void* user);   /* NULL = rien ; level = HostLogLevel (0 info, 1 warning, 2 error) */
    void* user;
} rg_host_options;

RG_API int32_t rg_api_version(void);
RG_API int32_t rg_frame_view_size(void);
RG_API int32_t rg_host_create(const rg_host_options* o, rg_host** out);
RG_API int32_t rg_host_start(rg_host* h);
RG_API int32_t rg_host_tick(rg_host* h, double real_dt, rg_frame_view* view);
RG_API int32_t rg_host_notify_key(rg_host* h, int32_t key_code);
RG_API int32_t rg_host_set_focused(rg_host* h, int32_t focused);
RG_API int32_t rg_host_send_action(rg_host* h, int32_t action);
RG_API int32_t rg_host_next_event(rg_host* h, rg_host_event* out); /* 1 = evenement sorti, 0 = file vide */
RG_API void rg_host_destroy(rg_host* h);                           /* NULL accepte */
RG_API int32_t rg_last_error(char* buffer, int32_t capacity);

#ifdef __cplusplus
}
#endif

#endif
