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

#define RG_API_VERSION 29

#define RG_EVENT_ACTION            0
#define RG_EVENT_NOTICE            1
#define RG_EVENT_COCKPIT           2
#define RG_EVENT_SIMULATION_FAULT  3
#define RG_EVENT_QUIT_REQUESTED    4
#define RG_EVENT_REPORT_CAPTURE    5   /* bouton « signaler » : ignore par le client Unreal */

#define RG_ACTION_DASHBOARD_PAGE_NEXT     7   /* rg_host_event.action (kind RG_EVENT_ACTION) = HostAction */
#define RG_ACTION_DASHBOARD_PAGE_PREVIOUS 8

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

#define RG_RENDER_AUTO           (-1)  /* reglage fin : le prereglage decide */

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

typedef struct rg_blob { const uint8_t* data; int32_t length; } rg_blob;   /* API 15 : memoire de la DLL, rg_content_free */

typedef struct rg_host_options {
    uint32_t struct_size;            /* sizeof(rg_host_options) = 112 ; autre valeur -> RG_E_ARGUMENT */
    const char* content_root;        /* requis */
    const char* user_data_dir;       /* NULL -> dossier du moteur (HostPaths.UserDataDirectory(engine)) */
    const char* vehicle_id;          /* NULL avec stage_id NULL -> requete de session ; ex. "porsche_992_gt3_cup" */
    const char* stage_id;            /* ex. "sebring" */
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
    uint8_t offline_step;            /* 0 ou 1 ; 1 = rg_host_tick avance la simulation de real_dt (fois la vitesse du rejeu) dans le thread
                                        appelant, sans boucle temps reel ; seulement avec un rejeu, sinon RG_E_ARGUMENT */
    uint8_t replay_cameras;          /* 0 ou 1 ; 1 = l'hote gere les cameras de rejeu (TV, poursuite, embarquee), API 14 */
    uint8_t simulated_controls;      /* 0 ou 1 ; 1 = peripheriques simules des verifications (rg_host_set_simulated_*), API 19 ;
                                        dans le bourrage de la structure, taille inchangee */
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
    const char* last_replay_path;    /* API 18 : copie du dernier essai enregistre (last.rgreplay), ecrite a l'arret de l'hote ; NULL si absent ; lire seulement si struct_size le couvre */
    const char* ffb_status_labels;   /* libelles UTF-8 de rg_ffb_sample.status, un par ligne (index = valeur de status) ; NULL si absent ; lire seulement si struct_size le couvre (ajout sans changement d'API) */
} rg_session_info;

/* Tailles relevees par le scenario Â« natif : informations de session Â» (miroirs C#, plateforme 64 bits). */
#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_vehicle_info) == 144, "rg_vehicle_info");
static_assert(sizeof(rg_session_info) == 216, "rg_session_info");
#  else
_Static_assert(sizeof(rg_vehicle_info) == 144, "rg_vehicle_info");
_Static_assert(sizeof(rg_session_info) == 216, "rg_session_info");
#  endif
#endif

/* Constantes de la scene statique et des champs de sol (miroirs de SceneConstants et HostBufferLimits du contrat, comparees par Â« natif : constantes (rg_host.h = enumerations de Host) Â»). */
#define RG_RIBBON_CELL_METERS    100   /* cote d'une cellule de regroupement des rubans (m) */
#define RG_SMALL_SCENERY_METERS  10    /* plus long cote (m) d'un petit decor, coupe plus tot */
#define RG_GROUND_FIELD_TEXELS   512   /* herbe ecrasee : texels par cote */
#define RG_GRASS_TEXEL_MILLIMETERS 80  /* herbe ecrasee : cote d'un texel (mm) */
#define RG_SOIL_RUT_TEXELS       1024  /* ornieres : texels par cote */
#define RG_RUT_TEXEL_MILLIMETERS 40    /* ornieres : cote d'un texel (mm) */
#define RG_VERGE_TEXELS          512   /* bas-cotes : texels par cote */
#define RG_VERGE_WINDOW_METERS   128   /* bas-cotes : cote de la fenetre (m) */
#define RG_VERGE_MAX_METERS      5     /* bas-cotes : distance codee au plus (m) */
#define RG_FFB_TELEMETRY_CAPACITY 1200 /* telemetrie FFB : echantillons du tampon (HostBufferLimits.FfbTelemetryCapacity) */

/* Regles de presentation communes aux deux clients (miroirs de PresentationConstants du contrat, comparees par Â« natif : constantes Â»). */
#define RG_FFB_GRAPH_WINDOW_SECONDS      2.5   /* graphe FFB : fenetre de temps (s) */
#define RG_FFB_MAX_SAMPLE_AGE_SECONDS    0.25  /* telemetrie FFB : age au-dela duquel l'echantillon est perime (s) */
#define RG_HUB_ATTITUDE_GAIN             2.0   /* moyeu de suspension : amplification du roulis et du tangage */
#define RG_DASHBOARD_NOTICE_SECONDS      1.6   /* ecran de bord : duree d'une notice (s) */
#define RG_DASHBOARD_NOTICE_FADE_SECONDS 0.3   /* ecran de bord : duree du fondu de la notice (s) */
#define RG_GT3_BIAS_BAR_SECONDS          3.0   /* ecran GT3 : duree d'affichage de la barre de repartition de frein (s) */
#define RG_PERSON_SWAY_AMPLITUDE_METERS  0.025 /* personnage de bord de piste : amplitude du balancement a la tete (m) */
#define RG_PERSON_SWAY_SPEED             1.4   /* personnage : vitesse angulaire (rad/s) */
#define RG_PERSON_SWAY_HEIGHT_METERS     1.6   /* personnage : hauteur dont le carre pondere le decalage (m) */
#define RG_PERSON_SWAY_PHASE_PER_INSTANCE 1.7  /* personnage : dephasage par instance (rad) */
#define RG_FLAG_WAVE_FLAP_METERS         0.25  /* drapeau : amplitude du battement pour la longueur de reference (m) */
#define RG_FLAG_WAVE_FLAP_SPEED          7.0   /* drapeau : vitesse du battement (rad/s) */
#define RG_FLAG_WAVE_FLAP_WAVELENGTH_METERS 3.0  /* drapeau : longueur d'onde du battement (m) */
#define RG_FLAG_WAVE_RIPPLE_METERS       0.08  /* drapeau : amplitude des plis (m) */
#define RG_FLAG_WAVE_RIPPLE_SPEED        16.0  /* drapeau : vitesse des plis (rad/s) */
#define RG_FLAG_WAVE_RIPPLE_WAVELENGTH_METERS 0.8 /* drapeau : longueur d'onde des plis (m) */
#define RG_FLAG_WAVE_REFERENCE_LENGTH_METERS 1.5  /* drapeau : longueur de reference des ondes (m) */
#define RG_FLAG_WAVE_FULL_WIND_MPS       8.0   /* drapeau : vent (m/s) donnant les ondes pleines */
#define RG_FLAG_WAVE_CALM_SHARE          0.35  /* drapeau : part des ondes conservee sans vent */
#define RG_FLAG_WAVE_CALM_DROOP          0.3   /* drapeau : tombe du bord libre sans vent, en longueurs */
#define RG_FLAG_WAVE_GUST_SPEED          1.93  /* drapeau : pulsation de la seconde rafale (rad/s) */
#define RG_FLAG_WAVE_LIFT_PHASE_RAD      1.2   /* drapeau : dephasage du relevement du bord libre (rad) */
#define RG_CLOUD_AMBIENT_COLOR_R         0.62  /* meteo : couleur ambiante lineaire vers laquelle tirent les nuages (poids ambient_color_weight) */
#define RG_CLOUD_AMBIENT_COLOR_G         0.69
#define RG_CLOUD_AMBIENT_COLOR_B         0.78
#define RG_CLOUD_FOG_COLOR_R             0.50  /* meteo : couleur lineaire du brouillard nuageux (poids cloud_weight) */
#define RG_CLOUD_FOG_COLOR_G             0.53
#define RG_CLOUD_FOG_COLOR_B             0.57
#define RG_CLOUD_SKY_AFFECT              0.9   /* meteo : part du ciel dans le brouillard sous nuages (poids cloud_weight) */
#define RG_CLOUD_BASE_ALTITUDE_METERS    1200.0  /* nuages : altitude de la base de la couche (m) */
#define RG_CLOUD_THICKNESS_METERS        1000.0  /* nuages : epaisseur de la couche (m) */
#define RG_CLOUD_PERIOD_METERS           12000.0 /* nuages : periode de la couverture et de la derive (m) */
#define RG_CLOUD_COVERAGE_SEED           37      /* nuages : graine de la texture de couverture */
#define RG_BIRD_WING_FLAP_DEG            60.0  /* oiseaux : battement de l'aile (deg) */
#define RG_BIRD_WING_TIP_FLAP_DEG        25.0  /* oiseaux : battement du bout d'aile (deg) */
#define RG_BIRD_WING_TIP_LAG_RAD         0.9   /* oiseaux : retard du bout d'aile (rad) */
#define RG_BIRD_NECK_BLEND_METERS        0.03  /* oiseaux : raccord du cou (m) */
#define RG_BIRD_NECK_MARGIN_METERS       0.02  /* oiseaux : marge sous le cou (m) */
#define RG_BIRD_SHADOW_MESH              0     /* oiseaux : maillage qui projette une ombre */
#define RG_BIRD_SHADOW_LOD               0     /* oiseaux : niveau de detail qui projette une ombre */
#define RG_GRASS_DENSITY_BOOST           1.08  /* herbe : facteur de la densite publiee (grass.densityByDistance) avant comparaison au rang d'une touffe */
#define RG_BIRD_CAPACITY                 256   /* oiseaux : instances au plus par image */

#define RG_ROAD_TEXTURE_RUBBER 0  /* RGB8 : gomme R, billes G, debris B ; stations repliees par blocs de 16 384 au plus */
#define RG_ROAD_TEXTURE_WATER  1   /* R8 : octet v, profondeur h = 0,005 * (v / 255)^2 m */
#define RG_ROAD_TEXTURE_GRASS_DAMAGE 2   /* RGBA8 512 x 512 : couchee, arrachee, direction X et Z (128 = 0) ; API 16 */
#define RG_ROAD_TEXTURE_SOIL_RUTS    3   /* R8 : ornieres ; API 16 */
#define RG_ROAD_TEXTURE_VERGE        4   /* R8 512 x 512 : distance au bitume et aux vibreurs, 5 m sur 255, fenetre de 128 m ; 0 octet sans carte (ajout sans changement d'API) */
#define RG_ROAD_TEXTURE_SCATTER      6   /* billes et debris poses par l'hote (rg_frame_view.scatter.revision) : en-tete de 32 octets (uint32 revision, int32 paves, billes, debris), table de paves de 48 octets (int32 pave, premiere bille, billes, premier debris, debris, reserve ; uint64 empreinte ; float centre X Y Z, reserve), puis billes (12 float : matrice 3 x 4 par lignes, repere moteur) puis debris (16 float : matrice 3 x 4 puis RGBA sRGB) ; FrameView 14 */
#define RG_ROAD_TEXTURE_VERGE_STATE  5   /* 12 octets : float origine X, float origine Y (m, plan du sol du moteur), uint32 revision (0 = pas de carte) */

#define RG_TEXTURE_R8   0          /* = HostTextureFormat.R8 */
#define RG_TEXTURE_RGB8 1          /* = HostTextureFormat.Rgb8 */

typedef struct rg_road_overlay_info {
    uint32_t struct_size;            /* sizeof(rg_road_overlay_info) = 104, a remplir par l'appelant ; autre valeur -> RG_E_ARGUMENT */
    int32_t ready;                   /* 1 = maillage construit ; 0 = construction en cours, rappeler a une image suivante */
    int32_t vertex_count;            /* 0 si ready = 0 */
    int32_t index_count;             /* multiple de 3 ; 0 si ready = 0 */
    const rg_vec3* positions;        /* repere du moteur (Unreal : cm) ; NULL si ready = 0 ; valable jusqu'a rg_host_destroy */
    const rg_vec3* normals;          /* unitaires, repere du moteur */
    const rg_vec2* uvs;              /* (station m, decalage lateral m) */
    const int32_t* indices;          /* triangles, ordre de l'hote */
    float road_length_m;
    int32_t rubber_station_cells;    /* 0 = pas d'etat de gomme (les 6 champs rubber_* valent alors 0) */
    int32_t rubber_lateral_cells;
    float rubber_half_width_m;
    int32_t rubber_width, rubber_height, rubber_format;    /* texture repliee, RG_TEXTURE_* */
    int32_t water_station_cells;     /* 0 = pas d'eau (les 7 champs water_* valent alors 0) */
    int32_t water_lateral_cells;
    float water_half_width_m;
    float water_wetness_reference_m; /* H0 de w = 1 - exp(-h / H0) */
    int32_t water_width, water_height, water_format;
} rg_road_overlay_info;

typedef struct rg_ffb_sample {       /* miroir de RgFfbSample ; API 16, etendu en API 17 (56 octets) */
    float sent_normalized, lateral_nm, vertical_nm, longitudinal_nm, raw_torque_nm, processed_torque_nm;
    float measured_torque_nm;        /* NaN sans mesure */
    float age_seconds;               /* age de l'echantillon a l'appel (s) */
    int64_t attempt;
    int64_t missed_samples;
    uint8_t saturated;
    uint8_t status;                  /* ForceFeedbackStatus */
    uint8_t reserved[6];             /* 0 */
} rg_ffb_sample;

typedef struct rg_skid_point {       /* miroir de SkidPointView (Pack 4) */
    rg_vec3 position;                /* repere du moteur (Unreal : cm) */
    rg_vec3 normal;                  /* unitaire */
    float width;                     /* unites du moteur (Unreal : cm) */
    float intensity01;
    uint32_t ribbon_id;              /* compteur * 4 + roue ; un nouveau ruban commence quand il change */
} rg_skid_point;
/* Miroir de TracksideObjectView ; validite des poses jusqu au tick hote suivant. */
typedef struct rg_trackside_object {
    uint32_t binding_index;
    rg_engine_transform pose;
    float compression_m;
    uint8_t family, flags;
} rg_trackside_object;
RG_STATIC_ASSERT(sizeof(rg_trackside_object) == 40, "rg_trackside_object");
/* API 25 : table statique de liaison, miroir de TracksideBindingView.
 * API 26 : decalages en fin de structure (repere ISO, metres, comme clip_center_m ; le client convertit comme un vecteur, sans translation). */
typedef struct rg_trackside_binding {
    uint32_t binding_index;            /* offset  0 : rang = rg_trackside_object.binding_index */
    int32_t  parent_index;             /* offset  4 : binding_index du parent, -1 si aucun */
    uint8_t  family;                   /* offset  8 : 1 = barriere de pneus, 2 = mobile */
    uint8_t  reserved[3];              /* offset  9 : zero */
    int32_t  visual_count;             /* offset 12 */
    rg_vec3  clip_center_m;            /* offset 16 */
    rg_vec3  clip_half_size_m;         /* offset 28 */
    const char* const* visual_keys;    /* offset 40 : visual_count chaines UTF-8 NUL ; NULL si visual_count == 0 */
    rg_vec3  visual_origin_offset_m;   /* offset 48 : API 26, origine du visuel dans le repere du corps */
    rg_vec3  local_offset_m;           /* offset 60 : API 26, position dans le repere du parent */
    rg_vec3  half_size_m;              /* offset 72 : API 26, demi-dimensions du corps (boite d'une piece sans visuel) */
    uint32_t reserved_tail;            /* offset 84 : zero */
} rg_trackside_binding;
RG_STATIC_ASSERT(sizeof(rg_trackside_binding) == 88, "rg_trackside_binding");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, half_size_m) == 72, "rg_trackside_binding.half_size_m");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, clip_center_m) == 16, "rg_trackside_binding.clip_center_m");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, visual_keys) == 40, "rg_trackside_binding.visual_keys");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, visual_origin_offset_m) == 48, "rg_trackside_binding.visual_origin_offset_m");
RG_STATIC_ASSERT(offsetof(rg_trackside_binding, local_offset_m) == 60, "rg_trackside_binding.local_offset_m");

/* API 21 : particules publiees par l'hote (plan 81). Miroirs de ParticleSpawnView et ParticleLookView (Pack 4). */
typedef struct rg_particle_spawn {
    rg_vec3 position;                /* repere du moteur (Unreal : cm) */
    rg_vec3 velocity;                /* unites du moteur par seconde */
    float scale;                     /* > 0 : echelle imposee ; 1 : tirage du client */
    uint32_t seed;
    uint8_t kind, car, wheel, surface, flags, reserved0;   /* kind : RG_PARTICLE_* ; car : 0 = joueur ; flags : bit 0 herbe, bit 1 boue */
    uint16_t reserved1;
} rg_particle_spawn;

typedef struct rg_particle_look {    /* longueurs en metres (Unreal x 100) */
    uint8_t kind, shape, collision, lit, fade, reserved0;
    uint16_t reserved1;
    float lifetime_s, lifetime_randomness, gravity_mps2, damping_min, damping_max, base_size_m, scale_min, scale_max,
          size_start, size_mid_t, size_mid, size_end, opacity_peak, spin_deg_per_s_max, shade_min, shade_max, bounce, friction;
    rg_vec3 color_linear;
    int32_t capacity_per_emitter;
} rg_particle_look;

#define RG_PARTICLE_KIND_COUNT 12
#define RG_PARTICLE_SPAWN_CAPACITY 4096

typedef struct rg_wiper_blade_info {
    const char* node;                /* WiperBladeInfo.Node */
    const char* pivot_marker;
    float sweep_angle_deg, rest_angle_deg, phase_deg, radius_m;
} rg_wiper_blade_info;

/* Ecrans de bord decrits en JSON (FrameView 23) : primitives resolues par l'hote, valeurs par image dans
   rg_dashboard_screen_view.elements[slot]. Enumerations en int32 : kind = DashboardPrimitiveKind (0 rect, 1 texte, 2 barre, 3 arc,
   4 LED, 5 image), align = DashboardTextAlign (0 gauche, 1 centre, 2 droite), font = DashboardFont (0 defaut, 1 sept segments),
   direction = DashboardBarDirection (0 droite, 1 gauche, 2 haut, 3 bas, 4 centree). */
typedef struct rg_dash_element_info {   /* DashboardElementInfo */
    int32_t kind;
    int32_t slot;                    /* indice des valeurs dans rg_dashboard_screen_view.elements */
    float x, y, width, height;       /* pixels de l'image ; y = ligne de base d'un texte de police par defaut */
    const char* fixed_text;          /* NULL = texte publie dans la vue */
    float font_size;
    int32_t align, font, max_lines;
    float stroke_width;
    int32_t direction;
    float start_degrees, end_degrees, thickness;
    int32_t image_count;             /* 0 hors kind image ; plusieurs = sequence (rg_dash_element_view.frame) */
    const char* const* image_paths;  /* relatifs au paquet du vehicule */
    float pivot_x, pivot_y;          /* pivot de la transformation animee, pixels de l'image */
} rg_dash_element_info;

typedef struct rg_dash_page_info {   /* DashboardPageInfo */
    const char* id;
    int32_t element_count;
    const rg_dash_element_info* elements;
} rg_dash_page_info;

typedef struct rg_dash_notice_info { /* DashboardNoticeInfo */
    float x, y, width, height;
    rg_hud_color fill, stroke;
    float stroke_width;
    rg_hud_color text_color;
    float font_size, text_baseline, padding;
    int32_t align, max_lines, fade;
} rg_dash_notice_info;

typedef struct rg_display_screen {   /* contenu de DashboardDisplayInfo hors geometrie de l'ecran */
    rg_hud_color background;
    const char* font_file;           /* police TrueType relative au paquet ; NULL = police par defaut du client */
    int32_t page_layout_count;       /* = rg_display_info.page_count */
    const rg_dash_page_info* page_layouts;
    int32_t layer_count;
    const rg_dash_element_info* layers;   /* calques a plat, dessines apres la page */
    int32_t has_notice;
    rg_dash_notice_info notice;
} rg_display_screen;

typedef struct rg_display_info {     /* DashboardDisplayInfo ; node NULL = absent */
    const char* node;
    int32_t width_px, height_px;
    float uv_origin[2], uv_size[2];
    int32_t uv_transposed;
    const rg_display_screen* screen; /* primitives des pages et des calques ; NULL = absent (remplace l'ancien layout) */
    int32_t page_count;
    const char* const* pages;
    const char* first_page;          /* NULL si absent */
} rg_display_info;

typedef struct rg_vehicle_visual_info {
    uint32_t struct_size;            /* sizeof, rempli par l'hote */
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
    const char* const* damage_zone_names;   /* ordre de l'enumeration, = indices de rg_damage_view */
    int32_t wiper_count;                     /* 0 = pas de balais */
    const rg_wiper_blade_info* wipers;
    const char* wiper_motor_marker;
    rg_display_info dashboard;
    rg_display_info lap_timer;
    const char* rain_light_node;
    int32_t rain_light_blink;
    float rain_light_hz;
    /* CabinLightingInfo (visual.cabinLighting) ; champs ajoutes en fin : lire seulement si struct_size les couvre. */
    int32_t cabin_lighting;                  /* 0 = section absente ou desactivee (champs suivants nuls) */
    float cabin_center_from_eye_m[3];        /* repere de l'oeil, comme Godot : X droite, Y haut, Z arriere */
    float cabin_size_m[3];
    float cabin_ambient_rgb[3];              /* couleur ambiante 0 a 1 (sRGB, comme le manifeste) */
    float cabin_ambient_energy, cabin_reflection_intensity;
    /* Limites du vehicule lues par les ecrans de bord (VehicleDynamicsInfo, = DashboardScreenLimits de Godot) ; API v8. */
    float idle_rpm, redline_rpm, water_alarm_c, oil_alarm_c;
    float fuel_capacity_kg, fuel_density_kg_per_l, pit_limit_kph;
    int32_t engine_map_count;                /* 0 = aucune cartographie nommee */
    const char* const* engine_map_names;
    /* Geometrie de pose d'un vehicule sans image detaillee (adversaires) ; VehicleDynamicsInfo ; API v10. */
    float front_wheel_radius_m;              /* rayon avant (l'arriere est rg_vehicle_info.wheel_radius_m) */
    float cg_height_m, cg_lateral_offset_m;  /* lateral : positif vers la droite */
    float static_sag_m;
    float suspension_travel_front_m, suspension_travel_rear_m;
    /* Description de scene ; API v15. Metres, axes du moteur (EngineCoordinates.Direction) ; 0 si la description est absente. */
    float driver_eye_m[3];                   /* oeil du pilote, repere du vehicule */
    float steering_pivot_m[3];               /* pivot du volant, repere du vehicule */
    /* Voyants et signaux du tableau de bord ; API v19. */
    int32_t dashboard_light_count;           /* 0 = pas de voyants ; 32 au plus */
    int32_t dashboard_signal_count;
    const char* const* dashboard_light_nodes;   /* ordre de rg_dashboard_screen_view.lights */
    const char* const* dashboard_signal_names;  /* indice = position dans rg_dashboard_view.values */
    /* Livree choisie ; API v28. Identifiant de visual.liveries (catalogue et textures : description de scene, rg_content_describe_vehicle,
       bloc liveries) ; "" sans livrees. Lire seulement si struct_size couvre le champ. */
    const char* livery_id;
} rg_vehicle_visual_info;

#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_road_overlay_info) == 104, "rg_road_overlay_info");
static_assert(sizeof(rg_skid_point) == 36, "rg_skid_point");
static_assert(sizeof(rg_particle_spawn) == 40, "rg_particle_spawn");
static_assert(sizeof(rg_particle_look) == 96, "rg_particle_look");
static_assert(sizeof(rg_ffb_sample) == 56, "rg_ffb_sample");
static_assert(offsetof(rg_ffb_sample, measured_torque_nm) == 24, "rg_ffb_sample.measured_torque_nm");
static_assert(offsetof(rg_ffb_sample, attempt) == 32, "rg_ffb_sample.attempt");
static_assert(offsetof(rg_ffb_sample, saturated) == 48, "rg_ffb_sample.saturated");
static_assert(offsetof(rg_road_overlay_info, positions) == 16, "rg_road_overlay_info.positions");
static_assert(offsetof(rg_road_overlay_info, road_length_m) == 48, "rg_road_overlay_info.road_length_m");
static_assert(offsetof(rg_road_overlay_info, water_station_cells) == 76, "rg_road_overlay_info.water_station_cells");
static_assert(offsetof(rg_road_overlay_info, water_format) == 100, "rg_road_overlay_info.water_format");
#  else
_Static_assert(sizeof(rg_road_overlay_info) == 104, "rg_road_overlay_info");
_Static_assert(sizeof(rg_skid_point) == 36, "rg_skid_point");
_Static_assert(sizeof(rg_particle_spawn) == 40, "rg_particle_spawn");
_Static_assert(sizeof(rg_particle_look) == 96, "rg_particle_look");
_Static_assert(sizeof(rg_ffb_sample) == 56, "rg_ffb_sample");
_Static_assert(offsetof(rg_ffb_sample, measured_torque_nm) == 24, "rg_ffb_sample.measured_torque_nm");
_Static_assert(offsetof(rg_ffb_sample, attempt) == 32, "rg_ffb_sample.attempt");
_Static_assert(offsetof(rg_ffb_sample, saturated) == 48, "rg_ffb_sample.saturated");
_Static_assert(offsetof(rg_road_overlay_info, positions) == 16, "rg_road_overlay_info.positions");
_Static_assert(offsetof(rg_road_overlay_info, road_length_m) == 48, "rg_road_overlay_info.road_length_m");
_Static_assert(offsetof(rg_road_overlay_info, water_station_cells) == 76, "rg_road_overlay_info.water_station_cells");
_Static_assert(offsetof(rg_road_overlay_info, water_format) == 100, "rg_road_overlay_info.water_format");
#  endif
#endif

/* Tailles relevees par le scenario Â« natif : visuel du vehicule Â». */
#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_wiper_blade_info) == 32, "rg_wiper_blade_info");
static_assert(sizeof(rg_dash_element_info) == 88, "rg_dash_element_info");
static_assert(sizeof(rg_dash_page_info) == 24, "rg_dash_page_info");
static_assert(sizeof(rg_dash_notice_info) == 56, "rg_dash_notice_info");
static_assert(sizeof(rg_display_screen) == 112, "rg_display_screen");
static_assert(sizeof(rg_display_info) == 72, "rg_display_info");
static_assert(sizeof(rg_vehicle_visual_info) == 464, "rg_vehicle_visual_info");
#  else
_Static_assert(sizeof(rg_wiper_blade_info) == 32, "rg_wiper_blade_info");
_Static_assert(sizeof(rg_dash_element_info) == 88, "rg_dash_element_info");
_Static_assert(sizeof(rg_dash_page_info) == 24, "rg_dash_page_info");
_Static_assert(sizeof(rg_dash_notice_info) == 56, "rg_dash_notice_info");
_Static_assert(sizeof(rg_display_screen) == 112, "rg_display_screen");
_Static_assert(sizeof(rg_display_info) == 72, "rg_display_info");
_Static_assert(sizeof(rg_vehicle_visual_info) == 464, "rg_vehicle_visual_info");
#  endif
#endif

#define RG_ANCHOR_INTERIOR      1  /* interior lu : le vehicule a un habitacle (vue interieure dans le cycle) */
#define RG_ANCHOR_SIDE_MIRRORS  2  /* side_mirror_left et side_mirror_right lus (les deux ou aucun) */

/* Ancrages de camera lus par le client sur son modele (= AnchorsCommand de l'hote).
   Repere ISO 8855 de la caisse (x avant, y gauche, z haut), metres, radians ; pas le repere du moteur. */
typedef struct rg_camera_anchors {
    uint32_t struct_size;            /* sizeof(rg_camera_anchors) = 88, a remplir par l'appelant ; autre valeur -> RG_E_ARGUMENT */
    uint32_t flags;                  /* RG_ANCHOR_* ; champ sans drapeau ignore ; drapeau inconnu -> RG_E_ARGUMENT */
    rg_vec3 hood;                    /* oeil de la vue capot */
    rg_vec3 interior;                /* oeil du pilote (marqueur DriverEye) */
    rg_vec3 rear;                    /* camera arriere (regard en arriere) */
    rg_vec3 side_mirror_left, side_mirror_right;   /* centres des retroviseurs de portiere */
    rg_vec3 head_offset;             /* deplacement de la tete du pilote */
    float head_pitch_down_rad, head_roll_left_rad;
} rg_camera_anchors;

#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_camera_anchors) == 88, "rg_camera_anchors");
#  else
_Static_assert(sizeof(rg_camera_anchors) == 88, "rg_camera_anchors");
#  endif
#endif

#define RG_MAX_WIPER_BLADES 4

/* Geometrie des balais lue par le client sur son modele (= WiperGeometry de l'hote).
   Repere ISO 8855 de la caisse (x avant, y gauche, z haut), metres ; positions depuis le milieu des essieux au sol du modele. */
typedef struct rg_wiper_blade_geometry {
    rg_quat glass_from_body;         /* rotation du repere de la caisse vers la vitre (+y normale, +z bras du marqueur) ; unitaire */
    rg_vec3 pivot_body_m;            /* broche du balai */
} rg_wiper_blade_geometry;

typedef struct rg_wiper_geometry {
    uint32_t struct_size;            /* sizeof(rg_wiper_geometry) = 132, a remplir par l'appelant ; autre valeur -> RG_E_ARGUMENT */
    int32_t blade_count;             /* = rg_vehicle_visual_info.wiper_count du joueur, meme ordre */
    rg_wiper_blade_geometry blades[RG_MAX_WIPER_BLADES];
    rg_vec3 motor_body_m;            /* moteur (marqueur wiper_motor_marker) */
} rg_wiper_geometry;

#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_wiper_blade_geometry) == 28, "rg_wiper_blade_geometry");
static_assert(sizeof(rg_wiper_geometry) == 132, "rg_wiper_geometry");
#  else
_Static_assert(sizeof(rg_wiper_blade_geometry) == 28, "rg_wiper_blade_geometry");
_Static_assert(sizeof(rg_wiper_geometry) == 132, "rg_wiper_geometry");
#  endif
#endif

/* Pare-brise lu par le client sur son modele (= WindscreenFrame de l'hote). Repere de la vitre : rectangle
   [0 ; width] x [0 ; height] en metres, origine en bas a gauche, y vers le haut de la pente. */
typedef struct rg_windscreen_blade {
    float pivot_x_m, pivot_y_m;      /* broche du balai */
    float zero_x, zero_y;            /* direction du bras modelise (angle 0) */
    float sense;                     /* +1 ou -1 : sens des angles croissants */
} rg_windscreen_blade;

typedef struct rg_windscreen_frame {
    uint32_t struct_size;            /* sizeof(rg_windscreen_frame) = 100, a remplir par l'appelant */
    int32_t blade_count;             /* 0, ou rg_vehicle_visual_info.wiper_count du joueur, meme ordre */
    float width_m, height_m;
    float inclination_rad;           /* au-dessus de l'horizontale */
    rg_windscreen_blade blades[RG_MAX_WIPER_BLADES];
} rg_windscreen_frame;

typedef struct rg_windscreen_drop {
    float x_m, y_m;                  /* centre, repere de la vitre */
    float radius_m;                  /* rayon de contact */
} rg_windscreen_drop;

/* Eau du pare-brise de la derniere image. */
typedef struct rg_windscreen_water {
    uint32_t struct_size;            /* sizeof(rg_windscreen_water) = 56, a remplir par l'appelant */
    int32_t wet;                     /* 0 : vitre seche, rien a dessiner */
    int32_t drop_count;              /* au plus RG_MAX_WINDSCREEN_DROPS */
    int32_t film_cells_x, film_cells_y;
    int32_t reserved;
    const rg_windscreen_drop* drops;
    const float* film_um;            /* epaisseur (um), film_cells_x * film_cells_y, premiere rangee en haut de la vitre */
    float swept_coverage;            /* API 19 : couverture moyenne des secteurs balayes, 0 a 1 ; 0 sans balai */
    float unswept_coverage;          /* API 19 : couverture hors balayage, 0 a 1 */
    float film_volume_m3;            /* API 19 : volume du film */
    int32_t reserved2;
} rg_windscreen_water;

#define RG_MAX_WINDSCREEN_DROPS 4096

#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_windscreen_blade) == 20, "rg_windscreen_blade");
static_assert(sizeof(rg_windscreen_frame) == 100, "rg_windscreen_frame");
static_assert(sizeof(rg_windscreen_drop) == 12, "rg_windscreen_drop");
static_assert(sizeof(rg_windscreen_water) == 56, "rg_windscreen_water");
#  else
_Static_assert(sizeof(rg_windscreen_blade) == 20, "rg_windscreen_blade");
_Static_assert(sizeof(rg_windscreen_frame) == 100, "rg_windscreen_frame");
_Static_assert(sizeof(rg_windscreen_drop) == 12, "rg_windscreen_drop");
_Static_assert(sizeof(rg_windscreen_water) == 56, "rg_windscreen_water");
#  endif
#endif

typedef struct rg_soft_parts_view {     /* = SoftPartsView */
    rg_driver_motion_view driver;
    rg_window_net_view window_net;
} rg_soft_parts_view;

typedef struct rg_dashboard_rehearsal { /* = DashboardRehearsalCommand */
    uint32_t struct_size;            /* sizeof(rg_dashboard_rehearsal) = 256, a remplir par l'appelant */
    int32_t page;
    double time_seconds;
    uint8_t active;                  /* 0 libere la repetition */
    uint8_t tyre_presence;           /* bit 0 temperature, 1 pression, 2 disques, 3 optimale */
    uint8_t reserved[2];
    rg_dashboard_view signals;
    rg_stage_view stage;
    rg_vec4 tyre_temperature_c, tyre_pressure_bar, disc_temperature_c, optimal_temperature_c;
} rg_dashboard_rehearsal;

typedef struct rg_wiper_rehearsal {     /* = WiperRehearsalCommand */
    uint32_t struct_size;            /* sizeof(rg_wiper_rehearsal) = 48, a remplir par l'appelant */
    uint8_t active, restart, passive, sweep_first;
    int32_t mode;                    /* 0 a 3 */
    rg_vec3 air, specific_force;     /* ISO */
    float step_seconds;
    int32_t steps;
    float rain_rate_mm_per_h;
} rg_wiper_rehearsal;

typedef struct rg_wiper_rehearsal_view { /* = WiperRehearsalView */
    rg_wipers_view view;
    uint8_t parked;
    uint8_t reserved[3];
} rg_wiper_rehearsal_view;

typedef struct rg_tire_geometry_view {  /* = TireGeometryView */
    float outer_radius_meters, rim_radius_meters, half_width_meters;
    uint8_t measured;
    uint8_t reserved[3];
} rg_tire_geometry_view;

typedef struct rg_grass_point_view {    /* = GrassPointView */
    float offset_x_meters, offset_z_meters, yaw_rad, scale, draw;
} rg_grass_point_view;

#if INTPTR_MAX == INT64_MAX
#  ifdef __cplusplus
static_assert(sizeof(rg_soft_parts_view) == 48, "rg_soft_parts_view");
static_assert(sizeof(rg_dashboard_rehearsal) == 256, "rg_dashboard_rehearsal");
static_assert(sizeof(rg_wiper_rehearsal) == 48, "rg_wiper_rehearsal");
static_assert(sizeof(rg_wiper_rehearsal_view) == 56, "rg_wiper_rehearsal_view");
static_assert(sizeof(rg_tire_geometry_view) == 16, "rg_tire_geometry_view");
static_assert(sizeof(rg_grass_point_view) == 20, "rg_grass_point_view");
#  else
_Static_assert(sizeof(rg_soft_parts_view) == 48, "rg_soft_parts_view");
_Static_assert(sizeof(rg_dashboard_rehearsal) == 256, "rg_dashboard_rehearsal");
_Static_assert(sizeof(rg_wiper_rehearsal) == 48, "rg_wiper_rehearsal");
_Static_assert(sizeof(rg_wiper_rehearsal_view) == 56, "rg_wiper_rehearsal_view");
_Static_assert(sizeof(rg_tire_geometry_view) == 16, "rg_tire_geometry_view");
_Static_assert(sizeof(rg_grass_point_view) == 20, "rg_grass_point_view");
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
RG_API int32_t rg_host_render_effects(rg_host* h);   /* masque des effets actifs, bit = rang de HostRenderEffect (0 a 21) ; negatif = erreur */
RG_API int32_t rg_host_display_mode(rg_host* h);     /* RG_DISPLAY_* ; negatif = erreur */
/* Reglage graphique fin, setting = RG_HOST_RENDER_SETTING_*. Valeur >= 0, RG_RENDER_AUTO (-1) = prereglage,
   -2 = erreur (poignee nulle, rang hors enumeration). */
RG_API int32_t rg_host_render_setting(rg_host* h, int32_t setting);
/* Valeur a appliquer, decidee par l'hote : le choix enregistre, sinon le prereglage de la qualite pour le moteur
   (sous Godot, RG_HOST_RENDER_SETTING_SUN_SHADOW_DISTANCE rend la valeur finale). Meme forme que rg_host_render_setting :
   -1 = RG_RENDER_AUTO (reglage que l'hote ne decide pas ou propre a l'autre moteur : le client garde son prereglage),
   -2 = erreur (poignee nulle, rang hors enumeration). A lire une fois au chargement, jamais par image. */
RG_API int32_t rg_host_render_setting_effective(rg_host* h, int32_t setting);
/* Repere de route a une station (m). center : centre de la route, repere du moteur (Unreal : cm).
   forward : direction horizontale unitaire. Station hors bornes : calee sur la premiere ou la derniere section. */
RG_API int32_t rg_host_road_frame(rg_host* h, float station_m, rg_vec3* center, rg_vec3* forward);
/* Superposition de la route : maillage, grilles et textures. Meme pointeurs a chaque appel une fois ready = 1. */
RG_API int32_t rg_host_road_overlay(rg_host* h, rg_road_overlay_info* out);
/* Copie la texture kind (RG_ROAD_TEXTURE_*) de la derniere image (apres rg_host_tick).
   dst NULL et capacity 0 : renvoie la taille requise. Renvoie les octets ecrits ; 0 = texture absente. */
RG_API int32_t rg_host_copy_road_texture(rg_host* h, int32_t kind, uint8_t* dst, int32_t capacity);
/* Copie les points de traces du dernier rg_host_tick (vides a chaque tick : appeler apres chaque tick).
   dst NULL et capacity 0 : renvoie le nombre disponible. Renvoie le nombre copie = min(capacity, disponible). */
/* Echantillons de telemetrie FFB du dernier rg_host_tick (HUD de telemetrie actif, API 16 ; champs etendus API 17). *count = nombre copie = min(capacity, disponible). */
RG_API int32_t rg_host_copy_ffb_telemetry(rg_host* h, rg_ffb_sample* out, int32_t capacity, int32_t* count);
RG_API int32_t rg_host_skid_points(rg_host* h, rg_skid_point* dst, int32_t capacity);
/* API 24 : poses/etats des objets dynamiques de bord de piste, ordre SessionInfo.trackside_objects. */
RG_API int32_t rg_host_trackside_objects(rg_host* h, rg_trackside_object* dst, int32_t capacity);
/* API 25 : table statique de liaison, un element par SessionInfo.trackside_objects (contrat-trackside.md). dst NULL : nombre d'entrees. */
RG_API int32_t rg_host_trackside_bindings(rg_host* h, rg_trackside_binding* dst, int32_t capacity);
/* API 23 : oiseaux de l'image (rg_bird, rg_frame_view.h). dst NULL et capacity 0 : nombre disponible ; sinon min(capacity, disponible) copies. */
RG_API int32_t rg_host_birds(rg_host* h, rg_bird* dst, int32_t capacity);
/* Visuel d'un vehicule : 0 = joueur, 1..opponent_count = adversaires (ordre de rg_session_info.opponents).
   Meme pointeur a chaque appel, valable jusqu'a rg_host_destroy. Hors bornes : RG_E_ARGUMENT. */
RG_API int32_t rg_host_vehicle_visual(rg_host* h, int32_t vehicle, const rg_vehicle_visual_info** out);
/* Ancrages de camera du joueur, pris en compte a l'image suivante ; a rappeler quand ils changent (centre de masse, tete).
   Valeur non finie parmi les champs lus : RG_E_ARGUMENT, ancrages inchanges. Sans appel : capot et arriere par defaut, pas d'habitacle. */
RG_API int32_t rg_host_set_anchors(rg_host* h, const rg_camera_anchors* anchors);
/* Geometrie du pneu d'une roue (0 a 3, ordre de rg_tyres_view), metres, mesuree par le client sur son maillage (API 17). Rayons et demi-largeur finis et > 0,
   sinon RG_E_ARGUMENT ; effet a l'image suivante. Sans appel : view.tyres.shapes[i].enabled reste a 0. */
/* Volumes de contact de la peluche du retroviseur central, mesures par le client sur son modele (API 18) : repere du modele (+X droite, +Y haut, +Z arriere),
   metres, relatifs au pivot de la ficelle. Boite (min et max) et plan de la vitre (point et normale sortante) : les deux pointeurs d'un groupe ou NULL pour les deux
   (groupe absent). loop_to_center_m (API 19) : distance de la boucle au centre mesuree sur la peluche, 0 si inconnue.
   Valeur non finie ou groupe incomplet : RG_E_ARGUMENT. L'hote recree le pendule ; sans appel, aucun contact (ecrasement nul). */
RG_API int32_t rg_host_set_keychain_contacts(rg_host* h, const float box_min_m[3], const float box_max_m[3], const float glass_point_m[3], const float glass_normal_m[3], float loop_to_center_m);
/* Boite englobante de la caisse du joueur, repere du moteur comme rg_host_set_anchors, metres (API 14). Valeur non finie : RG_E_ARGUMENT. */
RG_API int32_t rg_host_set_body_bounds(rg_host* h, const float min_meters[3], const float max_meters[3]);
/* Geometrie des balais du joueur, entre rg_host_create et rg_host_start (apres : RG_E_STATE). Vehicule sans balais, blade_count
   different, valeur non finie ou quaternion non unitaire : RG_E_ARGUMENT. Sans appel : aucun balai (rg_wipers_view.blade_count = 0). */
RG_API int32_t rg_host_set_wiper_geometry(rg_host* h, const rg_wiper_geometry* geometry);
/* Pare-brise du joueur : des l'image suivante l'hote fait tourner son eau (repartie a sec a chaque appel).
   Dimensions non positives, valeur non finie, blade_count ni 0 ni celui du vehicule, sense autre que +1/-1 : RG_E_ARGUMENT. */
RG_API int32_t rg_host_set_windscreen(rg_host* h, const rg_windscreen_frame* frame);
/* Eau du pare-brise apres rg_host_tick. Sans rg_host_set_windscreen : wet = 0, aucune goutte, pointeurs nuls.
   Pointeurs valables jusqu'a rg_host_destroy ou au prochain rg_host_set_windscreen ; contenu reecrit a chaque appel. */
RG_API int32_t rg_host_windscreen_water(rg_host* h, rg_windscreen_water* out);
RG_API int32_t rg_last_error(char* buffer, int32_t capacity);

/* API 19 : calculs de presentation tenus par l'hote (le client applique ces resultats sans les recalculer). */
/* Pilote et filet stabilises depuis le repos (120 Hz) sous une force specifique du modele (m/s2), sans toucher a la partie. */
RG_API int32_t rg_host_settle_soft_parts(rg_host* h, const float specific_force_mps2[3], float seconds, rg_soft_parts_view* out);
/* Repetition du tableau de bord : tant qu'elle est active, rg_host_tick publie ce resultat dans view.dash_screen. */
RG_API int32_t rg_host_rehearse_dashboard(rg_host* h, const rg_dashboard_rehearsal* command, rg_dashboard_screen_view* out);
/* Repetition des essuie-glaces : tant qu'elle est active, rg_host_tick publie sa vue dans view.wipers. */
RG_API int32_t rg_host_rehearse_wipers(rg_host* h, const rg_wiper_rehearsal* command, rg_wiper_rehearsal_view* out);
/* Sommets bruts du pneu d'une roue (0 a 3), repere de la roue (axial vers la gauche, avant, bas), metres, mesures par l'hote.
   Echec de mesure : out->measured = 0 et geometrie de la roue remise a 0. */
RG_API int32_t rg_host_set_tire_points(rg_host* h, int32_t wheel, const rg_vec3* points_afd, int32_t count, rg_tire_geometry_view* out);
/* Placements d'herbe d'un pave, indice j * cote + i. Renvoie le nombre de points ecrits. */
RG_API int32_t rg_host_grass_chunk(rg_host* h, int32_t cell_x, int32_t cell_z, rg_grass_point_view* out, int32_t capacity);

/* API 21 : particules. dst NULL et capacity 0 : nombre disponible ; sinon min(capacity, disponible) copies ; *dropped (peut etre NULL) = abandonnees. */
RG_API int32_t rg_host_particle_spawns(rg_host* h, rg_particle_spawn* dst, int32_t capacity, int32_t* dropped);
/* Apparences par kind (RG_PARTICLE_KIND_COUNT lignes au plus), constantes pendant une session ; renvoie le nombre ecrit. */
RG_API int32_t rg_host_particle_looks(rg_host* h, rg_particle_look* dst, int32_t capacity);

/* API 19 : commandes du client (camera, rejeu). Vecteurs et positions en repere du moteur. */
RG_API int32_t rg_host_free_camera_dragging(rg_host* h);   /* 1 pendant un glisser de la camera libre (capturer la souris), 0 sinon */
/* Entrees de vol continues (gardees pour l'image suivante quand op = 0) ou operation ponctuelle (op = FreeCameraOp, 1 a 14 ; a, b). */
RG_API int32_t rg_host_set_free_camera(rg_host* h, int32_t fly, const float fly_axes[3], int32_t fast, int32_t slow, int32_t op, float a, float b);
RG_API int32_t rg_host_set_viewer(rg_host* h, const float position[3], const float forward[3], const float up[3]);   /* camera affichee : ecouteur audio */
RG_API int32_t rg_host_replay_command(rg_host* h, int32_t kind, float value);   /* 0 pause, 1 plus vite, 2 moins vite, 3 vitesse d'indice value, 4 redemarrer */

/* API 19 : verification (scripts), hors image. */
typedef void (*rg_rubber_profile)(float offset_m, float* rubber, float* marbles, float* debris, void* user);
typedef struct rg_rubber_fixture {
    int32_t station_cells, lateral_cells;
    float half_width_m;
    int32_t width, height;           /* texture repliee RGB8 */
    int32_t version;
    int32_t has_debris;
    int32_t pixel_bytes;
    const uint8_t* pixels;           /* memoire de la DLL, jusqu'a la fixture suivante ou rg_host_destroy */
} rg_rubber_fixture;
typedef struct rg_water_fixture {
    float cloud_cover01, intensity, off_road_depth_m;
    int32_t width, height;           /* texture repliee R8 */
    int32_t version;
    float deepest_station_m, deepest_offset_m;
    int32_t deepest_r8;
    int32_t pixel_bytes;
    const uint8_t* pixels;           /* memoire de la DLL, jusqu'a la fixture suivante ou rg_host_destroy */
    rg_weather_look_view look;       /* aspect de la scene pour ce ciel, cette pluie et ce sol */
} rg_water_fixture;

RG_API int32_t rg_host_set_rain_override(rg_host* h, float intensity01);   /* negatif : la pluie suit la meteo */
RG_API int32_t rg_host_force_tire_shape(rg_host* h, int32_t wheel, float radial, float lateral, float longitudinal, float inclination_rad, rg_tire_shape_view* out);
RG_API int32_t rg_host_paint_rubber_fixture(rg_host* h, rg_rubber_profile profile, void* user, rg_rubber_fixture* out);   /* 1 = rempli, 0 = pas d'etat de gomme */
RG_API int32_t rg_host_publish_water_fixture(rg_host* h, rg_water_fixture* out);   /* 1 = rempli, 0 = pas d'etat d'eau */
RG_API int32_t rg_host_present_free(rg_host* h, const float car_position[3], const float car_rotation[4], double delta_seconds, rg_camera_view* out);
RG_API int32_t rg_host_ground_height(rg_host* h, const float position[3], float* out);   /* NaN sans echantillon */
/* Actions de cockpit et de siege par leur nom (ControlActionKind) ; nom inconnu : RG_E_ARGUMENT. Textes UTF-8 d'au moins 512 octets. */
RG_API int32_t rg_host_adjust_cockpit(rg_host* h, const char* action, char* refusal, int32_t capacity);   /* refusal vide si appliquee */
RG_API int32_t rg_host_adjust_seat(rg_host* h, const char* action);
RG_API int32_t rg_host_duplicate_profile(rg_host* h, const char* name, char* error, int32_t capacity);   /* error vide si applique */
/* Peripheriques simules (base, rim, pedals, handbrake, shifter) ; sans rg_host_options.simulated_controls : RG_E_STATE. */
RG_API int32_t rg_host_set_simulated_connected(rg_host* h, const char* fixture, int32_t connected);
RG_API int32_t rg_host_set_simulated_axis(rg_host* h, const char* fixture, int32_t code, float value);
RG_API int32_t rg_host_set_simulated_button(rg_host* h, const char* fixture, int32_t code, int32_t down);

/* Description de scene (API 15), sans hote : ni rg_host_create, ni verrou du dossier utilisateur ; utilisable pendant qu'un jeu tourne.
   JSON UTF-8 sans BOM (version 1, contrat-natif-scene.md), memoire allouee par la DLL et liberee par rg_content_free. Echec : code
   de l'API, blob vide, message dans rg_last_error. */
/* API 20 : l'objet look porte aussi le vocabulaire generique (materials, layers, ground, vegetation, water, nodes, emitters, lights). */
RG_API int32_t rg_content_describe_stage(const char* content_dir, const char* stage_id, rg_blob* out);
RG_API int32_t rg_content_describe_vehicle(const char* content_dir, const char* vehicle_id, rg_blob* out);
RG_API void rg_content_free(rg_blob* blob);

#ifdef __cplusplus
}
#endif

#endif

