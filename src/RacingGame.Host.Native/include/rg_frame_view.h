/* Fichier genere par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. Ne pas modifier. */
#pragma once
#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
#  define RG_STATIC_ASSERT(cond, msg) static_assert(cond, msg)
#else
#  define RG_STATIC_ASSERT(cond, msg) _Static_assert(cond, msg)
#endif

#define RG_FRAME_VIEW_VERSION 29
#define RG_HOST_RENDER_SETTING_RESOLUTION_SCALE 0
#define RG_HOST_RENDER_SETTING_SHADOW_QUALITY 1
#define RG_HOST_RENDER_SETTING_GLOBAL_ILLUMINATION 2
#define RG_HOST_RENDER_SETTING_REFLECTION_QUALITY 3
#define RG_HOST_RENDER_SETTING_VEGETATION_DISTANCE 4
#define RG_HOST_RENDER_SETTING_GRASS_DENSITY 5
#define RG_HOST_RENDER_SETTING_PARTICLE_DENSITY 6
#define RG_HOST_RENDER_SETTING_FRAME_RATE_LIMIT 7
#define RG_HOST_RENDER_SETTING_VERTICAL_SYNC 8
#define RG_HOST_RENDER_SETTING_GODOT_SHADOW_DISTANCE 9
#define RG_HOST_RENDER_SETTING_GODOT_UPSCALER 10
#define RG_HOST_RENDER_SETTING_GODOT_ANTI_ALIASING 11
#define RG_HOST_RENDER_SETTING_UNREAL_ANTI_ALIASING 12
#define RG_HOST_RENDER_SETTING_UNREAL_DLSS 13
#define RG_HOST_RENDER_SETTING_UNREAL_FRAME_GENERATION 14
#define RG_HOST_RENDER_SETTING_UNREAL_HARDWARE_RAY_TRACING 15
#define RG_HOST_RENDER_SETTING_UNREAL_VIRTUAL_SHADOW_MAPS 16
#define RG_HOST_RENDER_SETTING_UNREAL_TEXTURE_QUALITY 17
#define RG_HOST_RENDER_SETTING_UNREAL_POST_PROCESS_QUALITY 18
#define RG_HOST_RENDER_SETTING_SPRAY_RANGE 19
#define RG_HOST_RENDER_SETTING_EMITTER_CAPACITY 20
#define RG_HOST_RENDER_SETTING_PARTICLE_COLLISION 21
#define RG_HOST_RENDER_SETTING_PARTICLE_LIGHTING 22
#define RG_HOST_RENDER_SETTING_PARTICLE_SOFT_FADE 23
#define RG_HOST_RENDER_SETTING_UNREAL_RAY_RECONSTRUCTION 24
#define RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_LIGHTING 25
#define RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_BOUNCES 26
#define RG_HOST_RENDER_SETTING_UNREAL_TRANSLUCENT_REFLECTIONS 27
#define RG_HOST_RENDER_SETTING_COLOR_LUT 28
#define RG_HOST_RENDER_SETTING_LENS_EFFECTS 29
#define RG_HOST_RENDER_SETTING_UNREAL_BLOOM_METHOD 30
#define RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD 31
#define RG_HOST_RENDER_SETTING_VOLUMETRIC_FOG_QUALITY 32
#define RG_HOST_RENDER_SETTING_LIGHT_SHAFTS 33
#define RG_HOST_RENDER_SETTING_EXHAUST_HAZE 34
#define RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES 35
#define RG_HOST_RENDER_SETTING_UNREAL_SCANNED_SURFACES 36
#define RG_HOST_RENDER_SETTING_TRACKSIDE_SCATTER 39
#define RG_HOST_RENDER_SETTING_UNREAL_LEAF_TRANSMISSION 40
#define RG_HOST_RENDER_SETTING_GRASS_VARIATION 41
#define RG_HOST_RENDER_SETTING_HEADLIGHT_SHADOWS 42
#define RG_HOST_RENDER_SETTING_OPPONENT_LIGHTS 43
#define RG_HOST_RENDER_SETTING_TRACK_LIGHTS 44
#define RG_HOST_RENDER_SETTING_PERF_OVERLAY 45
#define RG_HOST_RENDER_SETTING_WALL_FOOT 46
#define RG_HOST_RENDER_SETTING_UNREAL_REFLEX 47
#define RG_HOST_RENDER_SETTING_UNREAL_DYNAMIC_RESOLUTION 48
#define RG_HOST_RENDER_SETTING_UNREAL_MEGA_LIGHTS 49
#define RG_HOST_RENDER_SETTING_UNREAL_HDR 50
#define RG_HOST_RENDER_SETTING_SKY_REALTIME 51
#define RG_HOST_RENDER_SETTING_UNREAL_VIEW_DISTANCE_QUALITY 52
#define RG_HOST_RENDER_SETTING_UNREAL_ANTI_ALIASING_QUALITY 53
#define RG_HOST_RENDER_SETTING_UNREAL_EFFECTS_QUALITY 54
#define RG_HOST_RENDER_SETTING_UNREAL_FOLIAGE_QUALITY 55
#define RG_HOST_RENDER_SETTING_UNREAL_SHADING_QUALITY 56
#define RG_HOST_RENDER_SETTING_UNREAL_LANDSCAPE_QUALITY 57
#define RG_HOST_RENDER_SETTING_UNREAL_LUMEN_DETAIL 58
#define RG_HOST_RENDER_SETTING_UNREAL_REFLECTION_METHOD 59
#define RG_HOST_RENDER_SETTING_UNREAL_CLOUD_DETAIL 60
#define RG_HOST_RENDER_SETTING_UNREAL_CLOUD_SHADOW_DETAIL 61
#define RG_HOST_RENDER_SETTING_UNREAL_HEAT_MIRAGE 62
#define RG_HOST_RENDER_SETTING_UNREAL_VIGNETTE 63
#define RG_HOST_RENDER_SETTING_UNREAL_MOTION_BLUR_AMOUNT 64
#define RG_HOST_RENDER_SETTING_UNREAL_RAIN_RIPPLES 65
#define RG_HOST_RENDER_SETTING_UNREAL_ROAD_RAIN_EFFECTS 66
#define RG_HOST_RENDER_SETTING_UNREAL_RAIN_DROPS 67
#define RG_HOST_RENDER_SETTING_UNREAL_MIST_PUFFS 68
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_QUALITY 69
#define RG_HOST_RENDER_SETTING_UNREAL_MATERIAL_QUALITY 70
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_REFRESH 71
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_RESOLUTION 72
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_DISTANCE 73
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_SSAO 74
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_SSIL 75
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_SSR 76
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_SDFGI 77
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_GLOW 78
#define RG_HOST_RENDER_SETTING_GODOT_MIRROR_VOLUMETRIC_FOG 79
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_REFRESH 80
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_RESOLUTION 81
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_DISTANCE 82
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_SSAO 83
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_REFLECTIONS 84
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_GLOBAL_ILLUMINATION 85
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_GLOW 86
#define RG_HOST_RENDER_SETTING_UNREAL_MIRROR_VOLUMETRIC_FOG 87
#define RG_HOST_RENDER_SETTING_GODOT_BODY_REFLECTION_REFRESH 90
#define RG_HOST_RENDER_SETTING_GODOT_BODY_REFLECTION_DISTANCE 91
#define RG_HOST_RENDER_SETTING_GODOT_BODY_REFLECTION_DETAIL 92
#define RG_HOST_RENDER_SETTING_GODOT_VEGETATION_SECTOR 93
#define RG_HOST_RENDER_SETTING_GODOT_OCCLUSION_CULLING 94
#define RG_HOST_RENDER_SETTING_UNREAL_SMOKE_PERSISTENCE 95
#define RG_HOST_RENDER_SETTING_UNREAL_SMOKE_SHADING 96
#define RG_HOST_RENDER_SETTING_UNREAL_SMOKE_MOTION 97
#define RG_HOST_RENDER_SETTING_UNREAL_SMOKE_EMISSION 98
#define RG_HOST_RENDER_SETTING_UNREAL_SMOKE_DETAIL 99
#define RG_HOST_RENDER_SETTING_UNREAL_TREE_WIND_DISTANCE 100
#define RG_HOST_RENDER_SETTING_UNREAL_TREE_SHADOW_WIND 101
#define RG_HOST_RENDER_SETTING_UNREAL_INSTANCE_UPDATE 102
#define RG_HOST_RENDER_SETTING_GODOT_SHADOW_ATLAS_SIZE 103
#define RG_HOST_RENDER_SETTING_GODOT_DLSS 104
#define RG_HOST_RENDER_SETTING_GODOT_REFLEX 105
#define RG_HOST_RENDER_SETTING_GODOT_FRAME_GENERATION 106
#define RG_HOST_RENDER_SETTING_UNREAL_SHARPNESS 107
#define RG_HOST_RENDER_SETTING_UNREAL_DLSS_MODEL 108
#define RG_HOST_RENDER_SETTING_GODOT_SCENERY_DETAIL 109
#define RG_HOST_RENDER_SETTING_GODOT_SCENERY_DISTANCE 110
#define RG_HOST_RENDER_SETTING_MIRROR_CADENCE 111
#define RG_HOST_RENDER_SETTING_MIRROR_CONTENT 112
#define RG_HOST_RENDER_SETTING_MIRROR_SHADOWS 113
#define RG_HOST_RENDER_SETTING_STATIC_SHADOWS 114
#define RG_HOST_RENDER_SETTING_SUN_SHADOW_CASCADES 115
#define RG_HOST_RENDER_SETTING_SUN_SHADOW_DISTANCE 116
#define RG_HOST_RENDER_SETTING_SCENERY_LEVEL 122
#define RG_HOST_RENDER_SETTING_TRACKSIDE_DISTANCE 123
#define RG_HOST_RENDER_SETTING_TRACKSIDE_SHADOWS 124
#define RG_HOST_RENDER_SETTING_TRACKSIDE_FAR_LIMIT 125
#define RG_HOST_RENDER_EFFECT_ALPHA_HASH 0
#define RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE 1
#define RG_HOST_RENDER_EFFECT_VOLUMETRIC_CLOUDS 2
#define RG_HOST_RENDER_EFFECT_CLOUD_SHADOWS 3
#define RG_HOST_RENDER_EFFECT_SDFGI 4
#define RG_HOST_RENDER_EFFECT_VOLUMETRIC_FOG 5
#define RG_HOST_RENDER_EFFECT_MOTION_BLUR 6
#define RG_HOST_RENDER_EFFECT_HEAT_HAZE 7
#define RG_HOST_RENDER_EFFECT_SCATTER 8
#define RG_HOST_RENDER_EFFECT_ROAD_PROBES 9
#define RG_HOST_RENDER_EFFECT_SURFACE_FAMILIES 10
#define RG_HOST_RENDER_EFFECT_FAR_SHADOWS 11
#define RG_HOST_RENDER_EFFECT_COLOR_GRADE 12
#define RG_HOST_RENDER_EFFECT_FILM_FINISH 13
#define RG_HOST_RENDER_EFFECT_SSAO 14
#define RG_HOST_RENDER_EFFECT_SSIL 15
#define RG_HOST_RENDER_EFFECT_SSR 16
#define RG_HOST_RENDER_EFFECT_WIND_TREES 17
#define RG_HOST_RENDER_EFFECT_WIND_BRANCHES 18
#define RG_HOST_RENDER_EFFECT_WIND_GRASS 19
#define RG_HOST_RENDER_EFFECT_WIND_IMPOSTORS 20
#define RG_HOST_RENDER_EFFECT_WIND_WAKE 21
#define RG_HOST_RENDER_EFFECT_SEASONS 22

#pragma pack(push, 4)

typedef struct rg_vec2 { float x, y; } rg_vec2;
typedef struct rg_vec3 { float x, y, z; } rg_vec3;
typedef struct rg_vec4 { float x, y, z, w; } rg_vec4;
typedef struct rg_quat { float x, y, z, w; } rg_quat;

typedef struct rg_engine_transform {
    rg_vec3 position;
    rg_quat rotation;
} rg_engine_transform;

typedef struct rg_wheel_view {
    rg_engine_transform hub;
    float steer_radians;
    float suspension_meters;
    float angular_speed_rad_per_sec;
    float camber_rad;
} rg_wheel_view;

typedef struct rg_wheels4 {
    rg_wheel_view items[4];
} rg_wheels4;

typedef struct rg_body_motion_view {
    rg_vec3 specific_force;
    rg_vec3 velocity;
    uint8_t is_valid;
} rg_body_motion_view;

typedef struct rg_suspension_hub_wheel_view {
    uint8_t guided;
    rg_vec3 wheel_center;
    rg_vec3 contact;
    rg_vec3 wheel_axis;
    rg_vec3 upper_inner0;
    rg_vec3 upper_inner1;
    rg_vec3 upper_outer;
    rg_vec3 lower_inner0;
    rg_vec3 lower_inner1;
    rg_vec3 lower_outer;
    rg_vec3 tie_rod_inner;
    rg_vec3 tie_rod_outer;
    rg_vec3 spring_inner;
    rg_vec3 spring_outer;
    float roll_center_height_meters;
    float compression01;
} rg_suspension_hub_wheel_view;

typedef struct rg_hub_wheels4 {
    rg_suspension_hub_wheel_view items[4];
} rg_hub_wheels4;

typedef struct rg_suspension_hub_view {
    uint8_t present;
    rg_hub_wheels4 wheels;
    float wheel_radius_meters;
    float tire_half_width_meters;
    rg_quat orientation_iso;
} rg_suspension_hub_view;

typedef struct rg_dynamics_view {
    float speed_mps;
    float engine_rpm;
    int32_t gear;
    rg_vec3 center_of_mass_from_axle_midpoint;
    uint8_t backfire_active;
    uint8_t brake_light_on;
    uint8_t has_wheel_speeds;
    rg_body_motion_view motion;
    rg_suspension_hub_view hub;
} rg_dynamics_view;

typedef struct rg_tire_cells96 {
    rg_vec2 items[96];
} rg_tire_cells96;

typedef struct rg_profile_points9 {
    rg_vec2 items[9];
} rg_profile_points9;

typedef struct rg_tire_shape_view {
    uint8_t enabled;
    float radial;
    float lateral;
    float longitudinal;
    float ground_inclination_rad;
    float bulge_factor;
    float cos_influence;
    rg_profile_points9 side;
    rg_profile_points9 section;
    float outer_radius_meters;
    float half_width_meters;
    float ground_depth_negative_meters;
    float ground_depth_positive_meters;
    float rim_radius_meters;
} rg_tire_shape_view;

typedef struct rg_tire_shapes4 {
    rg_tire_shape_view items[4];
} rg_tire_shapes4;

typedef struct rg_tire_emission_view {
    double rubber_smoke_kg;
    double steam_kg;
    double water_spray_kg;
    double soil_dust_kg;
    double soil_debris_kg;
    rg_vec3 ejection_velocity;
    int32_t surface;
} rg_tire_emission_view;

typedef struct rg_tire_emissions4 {
    rg_tire_emission_view items[4];
} rg_tire_emissions4;

typedef struct rg_tyres_view {
    rg_vec4 temperature_c;
    rg_vec4 pressure_bar;
    rg_vec4 wear01;
    rg_vec4 brake_disc_temperature_c;
    rg_vec4 optimal_temperature_c;
    rg_vec4 flat_spot_depth_mm;
    uint8_t presence;
    rg_tire_cells96 cells;
    rg_tire_shapes4 shapes;
    rg_tire_emissions4 emissions;
    int32_t aero_count;
    rg_vec4 aero_openings;
} rg_tyres_view;

typedef struct rg_dashboard_values29 {
    float items[29];
} rg_dashboard_values29;

typedef struct rg_dashboard_view {
    rg_dashboard_values29 values;
    uint64_t available_mask;
} rg_dashboard_view;

typedef struct rg_stage_view {
    double elapsed_seconds;
    double delta_seconds;
    double best_seconds;
    float progress01;
    int32_t checkpoints_passed;
    int32_t checkpoint_count;
    int32_t state;
    uint8_t flags;
    uint8_t has_delta;
    uint8_t has_best;
} rg_stage_view;

typedef struct rg_damage_weights10 {
    float items[10];
} rg_damage_weights10;

typedef struct rg_damage_view {
    rg_damage_weights10 crush_meters;
    float engine_damage01;
    float coolant_fraction01;
    float rack_offset_rad;
    uint8_t broken_wheel_mask;
    uint8_t splitter_detached;
    uint8_t wing_detached;
    uint8_t engine_seized;
    uint8_t damage_warning;
    rg_damage_weights10 zone_weight01;
} rg_damage_view;

typedef struct rg_wipers_view {
    int32_t blade_count;
    rg_vec4 yaw_rad;
    rg_vec4 drive_angles_rad;
    rg_vec4 lift_rad;
} rg_wipers_view;

typedef struct rg_camera_view {
    rg_engine_transform pose;
    float fov_degrees;
    int32_t view_index;
    float seat_forward_meters;
    float seat_up_meters;
    uint8_t free_active;
    uint8_t free_flying;
    uint8_t looking_back;
    float free_distance_meters;
    float free_elevation_degrees;
    rg_vec3 free_pivot;
    uint8_t replay_shot;
} rg_camera_view;

typedef struct rg_weather_look_view {
    float sun_factor;
    float ambient_energy_factor;
    float background_factor;
    float ambient_color_weight;
    float cloud_weight;
    float fog_density;
    uint8_t adjustment_enabled;
    float adjustment_saturation;
    float off_road_wetness;
} rg_weather_look_view;

typedef struct rg_utf8_text32 {
    uint8_t items[32];
} rg_utf8_text32;

typedef struct rg_weather_view {
    float rain01;
    float rain_rate_mm_per_hour;
    float hud_intensity_percent;
    rg_weather_look_view look;
    int32_t hud_trend;
    int32_t hud_water_level;
    rg_utf8_text32 tire_compound;
    uint8_t hud_visible;
    float cloud_cover01;
    float air_temperature_c;
    rg_vec3 wind_velocity;
    float wind_mean_mps;
    rg_vec3 wind_scroll_meters;
} rg_weather_view;

typedef struct rg_replay_view {
    uint8_t active;
    uint8_t user_paused;
    uint8_t ended;
    uint8_t awaiting_start;
    double time_scale;
    int64_t latest_tick;
    double simulation_seconds;
    float stage_progress;
} rg_replay_view;

typedef struct rg_inputs_view {
    float steering_wheel_radians;
    float steering01;
    float throttle01;
    float brake01;
    float clutch01;
    float handbrake01;
    uint8_t input_hud_visible;
    uint8_t suspension_hub_visible;
    uint8_t tyres_hud_visible;
} rg_inputs_view;

typedef struct rg_ground_view {
    uint32_t skid_point_count;
    uint32_t rubber_revision;
    uint32_t water_revision;
} rg_ground_view;

typedef struct rg_health_view {
    uint8_t faulted;
    int64_t fault_tick;
} rg_health_view;

typedef struct rg_opponent_wheel {
    float spin_rad;
    float steer_rad;
    float suspension_meters;
} rg_opponent_wheel;

typedef struct rg_opponent_wheels {
    rg_opponent_wheel items[4];
} rg_opponent_wheels;

typedef struct rg_opponent_view {
    rg_engine_transform body;
    rg_opponent_wheels wheels;
} rg_opponent_view;

typedef struct rg_opponent_views {
    rg_opponent_view items[31];
} rg_opponent_views;

typedef struct rg_spray_wheel_view {
    float bow_kg_per_s;
    float jet_kg_per_s;
} rg_spray_wheel_view;

typedef struct rg_spray_wheel_views {
    rg_spray_wheel_view items[4];
} rg_spray_wheel_views;

typedef struct rg_spray_car_view {
    rg_spray_wheel_views wheels;
    rg_vec3 velocity;
} rg_spray_car_view;

typedef struct rg_spray_car_views {
    rg_spray_car_view items[32];
} rg_spray_car_views;

typedef struct rg_spray_puff_view {
    rg_vec3 position;
    float radius_meters;
    float optical_depth;
    int32_t car;
} rg_spray_puff_view;

typedef struct rg_spray_puff_views {
    rg_spray_puff_view items[512];
} rg_spray_puff_views;

typedef struct rg_ffb_view {
    int32_t simulation_hz;
    int32_t feedback_hz;
    int32_t effective_feedback_hz;
    uint8_t loop_state;
    int32_t requested_hz;
    float achieved_hz;
    float achieved_batch_hz;
    float average_calculation_ms;
    float max_calculation_ms;
    float average_lateness_ms;
    float max_lateness_ms;
    float publish_to_send_average_ms;
    float publish_to_send_max_ms;
    int32_t over_budget_batches;
    int32_t catch_up_batches;
    int32_t dropped_batches;
    float wheel_to_physics_average_ms;
    float wheel_to_physics_p99_ms;
    float wheel_to_physics_max_ms;
    float wheel_to_torque_average_ms;
    float wheel_to_torque_p99_ms;
    float wheel_to_torque_max_ms;
    float wheel_to_image_average_ms;
    float wheel_to_image_p99_ms;
    float wheel_to_image_max_ms;
} rg_ffb_view;

typedef struct rg_utf8_text128 {
    uint8_t items[128];
} rg_utf8_text128;

typedef struct rg_hud_color_f {
    float r;
    float g;
    float b;
    float energy;
} rg_hud_color_f;

typedef struct rg_disc_glow4 {
    rg_hud_color_f items[4];
} rg_disc_glow4;

typedef struct rg_water_film_view {
    float accel_x_mps2;
    float accel_y_mps2;
    float dt;
    float wet;
    float rain_gain;
    float flow_gain;
    float merge_gain;
    float clear_film;
} rg_water_film_view;

typedef struct rg_vehicle_surface_view {
    float spray;
    float front;
    float top;
    float wet;
    float dust;
    float scratch;
    float bugs;
    float rubber;
    rg_disc_glow4 disc_glow;
    rg_water_film_view water_film;
} rg_vehicle_surface_view;

typedef struct rg_utf8_text64 {
    uint8_t items[64];
} rg_utf8_text64;

typedef struct rg_hud_color {
    uint8_t r;
    uint8_t g;
    uint8_t b;
    uint8_t a;
} rg_hud_color;

typedef struct rg_hud_color4 {
    rg_hud_color items[4];
} rg_hud_color4;

typedef struct rg_hud_tire_bands {
    rg_hud_color items[12];
} rg_hud_tire_bands;

typedef struct rg_hud_view {
    rg_utf8_text32 speed;
    rg_utf8_text32 rpm;
    rg_utf8_text32 gear;
    rg_utf8_text32 steering;
    rg_utf8_text32 road_wheels;
    rg_utf8_text32 fuel;
    rg_utf8_text64 stage;
    rg_utf8_text64 weather;
    rg_hud_color fuel_color;
    float steering_fraction;
    uint8_t weather_visible;
    rg_hud_color4 tire_tiles;
    rg_hud_tire_bands tire_bands;
    rg_utf8_text64 replay_status;
    rg_utf8_text64 replay_warning;
    rg_utf8_text64 replay_help;
    uint8_t replay_ended;
} rg_hud_view;

typedef struct rg_utf8_text16 {
    uint8_t items[16];
} rg_utf8_text16;

typedef struct rg_dash_slot_view {
    rg_utf8_text16 text;
    rg_hud_color color;
    float value;
    uint8_t present;
} rg_dash_slot_view;

typedef struct rg_dash_slots {
    rg_dash_slot_view items[32];
} rg_dash_slots;

typedef struct rg_dash_wheel_view {
    rg_utf8_text16 temp;
    rg_utf8_text16 pressure;
    rg_utf8_text16 brake;
    rg_hud_color temp_color;
    rg_hud_color brake_color;
    rg_hud_color wear_color;
    float wear_bar01;
    uint8_t wear_present;
    uint8_t flat_spot;
} rg_dash_wheel_view;

typedef struct rg_dash_wheels {
    rg_dash_wheel_view items[4];
} rg_dash_wheels;

typedef struct rg_dash_led_view {
    float r;
    float g;
    float b;
    float intensity;
    uint8_t lit;
} rg_dash_led_view;

typedef struct rg_dash_leds {
    rg_dash_led_view items[32];
} rg_dash_leds;

typedef struct rg_dash_element_view {
    rg_utf8_text32 text;
    rg_hud_color color;
    rg_hud_color secondary;
    float value;
    float offset_x;
    float offset_y;
    float scale;
    float rotation_degrees;
    float opacity;
    uint16_t frame;
    uint8_t visible;
} rg_dash_element_view;

typedef struct rg_dash_elements {
    rg_dash_element_view items[160];
} rg_dash_elements;

typedef struct rg_dashboard_screen_view {
    uint8_t page;
    uint8_t page_count;
    rg_dash_slots slots;
    float delta_seconds;
    uint8_t delta_present;
    rg_dash_wheels wheels;
    rg_dash_leds lights;
    uint8_t light_count;
    uint8_t lap_timer_page;
    rg_dash_elements elements;
} rg_dashboard_screen_view;

typedef struct rg_weather_fx_view {
    rg_vec2 cloud_offset_meters;
    float cloud_cover01;
    float heat_haze01;
    float rain_amount01;
    float rain_lifetime_seconds;
    float rain_streak_meters;
    rg_vec3 camera_air_velocity;
    float camera_sheltered01;
} rg_weather_fx_view;

typedef struct rg_emission_spawn_view {
    uint16_t smoke;
    uint16_t steam;
    uint16_t dust;
    uint16_t debris;
    uint16_t grass;
    uint16_t sheets;
    uint16_t clods;
} rg_emission_spawn_view;

typedef struct rg_emission_spawns4 {
    rg_emission_spawn_view items[4];
} rg_emission_spawns4;

typedef struct rg_soil_style_view {
    float grain_kg;
    float size_meters;
    float grass_grain_kg;
} rg_soil_style_view;

typedef struct rg_soil_style4 {
    rg_soil_style_view items[4];
} rg_soil_style4;

typedef struct rg_spray_spawns {
    uint16_t items[128];
} rg_spray_spawns;

typedef struct rg_effects_view {
    rg_emission_spawns4 spawns;
    rg_soil_style4 styles;
    uint16_t spray_puff_spawn;
    uint32_t grass_damage_revision;
    uint32_t soil_rut_revision;
    rg_vec2 ground_field_origin_meters;
    rg_spray_spawns spray_bow_spawns;
    rg_spray_spawns spray_jet_spawns;
} rg_effects_view;

typedef struct rg_driver_motion_view {
    rg_vec3 torso_offset_meters;
    rg_vec3 head_offset_meters;
    float head_pitch_rad;
    float head_roll_rad;
} rg_driver_motion_view;

typedef struct rg_mirror_setting_view {
    float yaw_degrees;
    float pitch_degrees;
    uint8_t custom;
} rg_mirror_setting_view;

typedef struct rg_mirror_settings4 {
    rg_mirror_setting_view items[4];
} rg_mirror_settings4;

typedef struct rg_view_settings_view {
    float view_motion_percent;
    rg_mirror_settings4 mirrors;
} rg_view_settings_view;

typedef struct rg_keychain_view {
    rg_vec3 position_meters;
    rg_vec3 velocity_mps;
    float twist_rad;
    float squash;
    float length_meters;
    rg_vec3 direction;
    rg_vec3 axis_x;
    float slackness;
    float loop_distance_meters;
} rg_keychain_view;

typedef struct rg_opponent_extra_view {
    float spray;
    float front;
    float top;
    float wet;
    float dust;
    rg_damage_weights10 zone_weight01;
    uint8_t broken_wheel_mask;
    uint8_t splitter_detached;
    uint8_t wing_detached;
} rg_opponent_extra_view;

typedef struct rg_opponent_extras {
    rg_opponent_extra_view items[31];
} rg_opponent_extras;

typedef struct rg_scatter_view {
    uint32_t revision;
    int32_t chunk_count;
    int32_t marble_count;
    int32_t debris_count;
} rg_scatter_view;

typedef struct rg_window_net_view {
    rg_vec3 center_offset_meters;
    float ripple_meters;
} rg_window_net_view;

typedef struct rg_body_anchors_view {
    rg_vec3 hood;
    rg_vec3 rear;
    uint8_t valid;
} rg_body_anchors_view;

typedef struct rg_wake_car {
    rg_vec3 position;
    float speed;
    rg_vec3 direction;
} rg_wake_car;

typedef struct rg_wake_cars {
    rg_wake_car items[8];
} rg_wake_cars;

typedef struct rg_wake_view {
    int32_t count;
    rg_wake_cars cars;
} rg_wake_view;

typedef struct rg_sky_view {
    uint8_t mode;
    rg_vec3 sun_direction;
    float sun_disc;
    rg_vec3 sun_transmittance;
    float sky_illuminance_rel;
    float exposure_offset_ev;
    rg_vec3 moon_direction;
    float moon_disc;
    float moon_illuminance_rel;
    float moon_surface_rel;
    rg_vec3 moon_color;
    float star_visibility;
    rg_quat celestial_rotation;
    float emissive_scale;
    uint8_t track_lights_on;
    float local_minutes;
} rg_sky_view;

typedef struct rg_opponent_lamp_flags {
    uint8_t items[31];
} rg_opponent_lamp_flags;

typedef struct rg_lamps_view {
    uint8_t player_flags;
    rg_opponent_lamp_flags opponent_flags;
} rg_lamps_view;

typedef struct rg_season_factors {
    uint8_t items[32];
} rg_season_factors;

typedef struct rg_season_view {
    uint8_t mode;
    float grass_green01;
    rg_season_factors leaf;
    rg_season_factors autumn;
    rg_season_factors bloom;
    rg_season_factors spring_flush;
} rg_season_view;

typedef struct rg_photo_view {
    uint8_t active;
    uint32_t capture_serial;
    float focal_mm;
    float f_number;
    float exposure_ev;
    float focus_meters;
    float near_sharp_meters;
    float far_sharp_meters;
} rg_photo_view;

typedef struct rg_powertrain_view {
    uint8_t push_to_pass_present;
    uint8_t push_to_pass_active;
    uint8_t hybrid_present;
    float push_to_pass_remaining_seconds;
    float push_to_pass_cooldown_seconds;
    float hybrid_energy_kj;
    float hybrid_energy01;
    float hybrid_power_kw;
} rg_powertrain_view;

typedef struct rg_render_schedule_view {
    uint32_t frame;
    uint8_t mirrors_due;
    uint8_t probe_due;
} rg_render_schedule_view;

typedef struct rg_race_standing_lines {
    rg_utf8_text32 items[10];
} rg_race_standing_lines;

typedef struct rg_race_hud_view {
    uint8_t visible;
    uint8_t lights_visible;
    uint8_t lights_on;
    rg_utf8_text16 position;
    rg_utf8_text16 lap;
    rg_utf8_text32 gap_ahead;
    rg_utf8_text64 penalty;
    rg_utf8_text64 banner;
    rg_hud_color banner_color;
    uint8_t banner_visible;
    uint8_t standings_visible;
    uint8_t standings_count;
    uint8_t standings_highlight;
    rg_race_standing_lines standings_lines;
} rg_race_hud_view;

typedef struct rg_frame_view {
    uint32_t version;
    uint32_t attempt_id;
    int64_t tick;
    double simulated_seconds;
    rg_engine_transform body;
    rg_wheels4 wheels;
    rg_dynamics_view dynamics;
    rg_tyres_view tyres;
    rg_dashboard_view dashboard;
    rg_stage_view stage;
    rg_damage_view damage;
    rg_wipers_view wipers;
    rg_camera_view camera;
    rg_weather_view weather;
    rg_replay_view replay;
    rg_inputs_view inputs;
    rg_ground_view ground;
    rg_health_view health;
    rg_opponent_views opponents;
    uint8_t opponent_count;
    rg_spray_car_views spray_cars;
    rg_spray_puff_views spray_puffs;
    int32_t spray_puff_count;
    float windscreen_spray_kg_per_m2_per_s;
    uint8_t pause_state;
    float resume_countdown;
    uint8_t transmission;
    rg_ffb_view ffb;
    float steering_lock_rad;
    rg_utf8_text128 gear_diagnostic;
    rg_vehicle_surface_view surface;
    rg_hud_view hud;
    rg_dashboard_screen_view dash_screen;
    rg_weather_fx_view weather_fx;
    rg_effects_view effects;
    rg_driver_motion_view driver;
    rg_view_settings_view view;
    rg_keychain_view keychain;
    rg_opponent_extras opponent_extras;
    rg_scatter_view scatter;
    rg_window_net_view window_net;
    rg_body_anchors_view body_anchors;
    rg_wake_view wake;
    uint8_t telemetry_panel_visible;
    uint32_t bird_count;
    rg_sky_view sky;
    rg_lamps_view lamps;
    rg_season_view season;
    rg_photo_view photo;
    uint32_t trackside_object_count;
    rg_powertrain_view powertrain;
    rg_render_schedule_view render_schedule;
    rg_race_hud_view race;
    rg_opponent_view ghost;
    uint8_t ghost_visible;
} rg_frame_view;

typedef struct rg_host_event {
    int32_t kind;
    int32_t action;
    float value;
    rg_utf8_text64 text;
} rg_host_event;

typedef struct rg_bird {
    rg_vec3 position;
    rg_quat orientation;
    float scale;
    float flap_phase01;
    float flap_amplitude01;
    float head01;
    uint8_t species;
    uint8_t mesh;
    uint8_t lod;
    uint8_t reserved;
} rg_bird;

#pragma pack(pop)

RG_STATIC_ASSERT(sizeof(rg_vec2) == 8, "rg_vec2");
RG_STATIC_ASSERT(sizeof(rg_vec3) == 12, "rg_vec3");
RG_STATIC_ASSERT(sizeof(rg_vec4) == 16, "rg_vec4");
RG_STATIC_ASSERT(sizeof(rg_quat) == 16, "rg_quat");
RG_STATIC_ASSERT(sizeof(rg_engine_transform) == 28, "rg_engine_transform");
RG_STATIC_ASSERT(offsetof(rg_engine_transform, position) == 0, "rg_engine_transform.position");
RG_STATIC_ASSERT(offsetof(rg_engine_transform, rotation) == 12, "rg_engine_transform.rotation");
RG_STATIC_ASSERT(sizeof(rg_wheel_view) == 44, "rg_wheel_view");
RG_STATIC_ASSERT(offsetof(rg_wheel_view, hub) == 0, "rg_wheel_view.hub");
RG_STATIC_ASSERT(offsetof(rg_wheel_view, steer_radians) == 28, "rg_wheel_view.steer_radians");
RG_STATIC_ASSERT(offsetof(rg_wheel_view, suspension_meters) == 32, "rg_wheel_view.suspension_meters");
RG_STATIC_ASSERT(offsetof(rg_wheel_view, angular_speed_rad_per_sec) == 36, "rg_wheel_view.angular_speed_rad_per_sec");
RG_STATIC_ASSERT(offsetof(rg_wheel_view, camber_rad) == 40, "rg_wheel_view.camber_rad");
RG_STATIC_ASSERT(sizeof(rg_wheels4) == 176, "rg_wheels4");
RG_STATIC_ASSERT(offsetof(rg_wheels4, items) == 0, "rg_wheels4.items");
RG_STATIC_ASSERT(sizeof(rg_body_motion_view) == 28, "rg_body_motion_view");
RG_STATIC_ASSERT(offsetof(rg_body_motion_view, specific_force) == 0, "rg_body_motion_view.specific_force");
RG_STATIC_ASSERT(offsetof(rg_body_motion_view, velocity) == 12, "rg_body_motion_view.velocity");
RG_STATIC_ASSERT(offsetof(rg_body_motion_view, is_valid) == 24, "rg_body_motion_view.is_valid");
RG_STATIC_ASSERT(sizeof(rg_suspension_hub_wheel_view) == 168, "rg_suspension_hub_wheel_view");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, guided) == 0, "rg_suspension_hub_wheel_view.guided");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, wheel_center) == 4, "rg_suspension_hub_wheel_view.wheel_center");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, contact) == 16, "rg_suspension_hub_wheel_view.contact");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, wheel_axis) == 28, "rg_suspension_hub_wheel_view.wheel_axis");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, upper_inner0) == 40, "rg_suspension_hub_wheel_view.upper_inner0");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, upper_inner1) == 52, "rg_suspension_hub_wheel_view.upper_inner1");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, upper_outer) == 64, "rg_suspension_hub_wheel_view.upper_outer");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, lower_inner0) == 76, "rg_suspension_hub_wheel_view.lower_inner0");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, lower_inner1) == 88, "rg_suspension_hub_wheel_view.lower_inner1");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, lower_outer) == 100, "rg_suspension_hub_wheel_view.lower_outer");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, tie_rod_inner) == 112, "rg_suspension_hub_wheel_view.tie_rod_inner");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, tie_rod_outer) == 124, "rg_suspension_hub_wheel_view.tie_rod_outer");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, spring_inner) == 136, "rg_suspension_hub_wheel_view.spring_inner");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, spring_outer) == 148, "rg_suspension_hub_wheel_view.spring_outer");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, roll_center_height_meters) == 160, "rg_suspension_hub_wheel_view.roll_center_height_meters");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_wheel_view, compression01) == 164, "rg_suspension_hub_wheel_view.compression01");
RG_STATIC_ASSERT(sizeof(rg_hub_wheels4) == 672, "rg_hub_wheels4");
RG_STATIC_ASSERT(offsetof(rg_hub_wheels4, items) == 0, "rg_hub_wheels4.items");
RG_STATIC_ASSERT(sizeof(rg_suspension_hub_view) == 700, "rg_suspension_hub_view");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_view, present) == 0, "rg_suspension_hub_view.present");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_view, wheels) == 4, "rg_suspension_hub_view.wheels");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_view, wheel_radius_meters) == 676, "rg_suspension_hub_view.wheel_radius_meters");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_view, tire_half_width_meters) == 680, "rg_suspension_hub_view.tire_half_width_meters");
RG_STATIC_ASSERT(offsetof(rg_suspension_hub_view, orientation_iso) == 684, "rg_suspension_hub_view.orientation_iso");
RG_STATIC_ASSERT(sizeof(rg_dynamics_view) == 756, "rg_dynamics_view");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, speed_mps) == 0, "rg_dynamics_view.speed_mps");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, engine_rpm) == 4, "rg_dynamics_view.engine_rpm");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, gear) == 8, "rg_dynamics_view.gear");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, center_of_mass_from_axle_midpoint) == 12, "rg_dynamics_view.center_of_mass_from_axle_midpoint");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, backfire_active) == 24, "rg_dynamics_view.backfire_active");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, brake_light_on) == 25, "rg_dynamics_view.brake_light_on");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, has_wheel_speeds) == 26, "rg_dynamics_view.has_wheel_speeds");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, motion) == 28, "rg_dynamics_view.motion");
RG_STATIC_ASSERT(offsetof(rg_dynamics_view, hub) == 56, "rg_dynamics_view.hub");
RG_STATIC_ASSERT(sizeof(rg_tire_cells96) == 768, "rg_tire_cells96");
RG_STATIC_ASSERT(offsetof(rg_tire_cells96, items) == 0, "rg_tire_cells96.items");
RG_STATIC_ASSERT(sizeof(rg_profile_points9) == 72, "rg_profile_points9");
RG_STATIC_ASSERT(offsetof(rg_profile_points9, items) == 0, "rg_profile_points9.items");
RG_STATIC_ASSERT(sizeof(rg_tire_shape_view) == 192, "rg_tire_shape_view");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, enabled) == 0, "rg_tire_shape_view.enabled");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, radial) == 4, "rg_tire_shape_view.radial");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, lateral) == 8, "rg_tire_shape_view.lateral");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, longitudinal) == 12, "rg_tire_shape_view.longitudinal");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, ground_inclination_rad) == 16, "rg_tire_shape_view.ground_inclination_rad");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, bulge_factor) == 20, "rg_tire_shape_view.bulge_factor");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, cos_influence) == 24, "rg_tire_shape_view.cos_influence");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, side) == 28, "rg_tire_shape_view.side");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, section) == 100, "rg_tire_shape_view.section");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, outer_radius_meters) == 172, "rg_tire_shape_view.outer_radius_meters");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, half_width_meters) == 176, "rg_tire_shape_view.half_width_meters");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, ground_depth_negative_meters) == 180, "rg_tire_shape_view.ground_depth_negative_meters");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, ground_depth_positive_meters) == 184, "rg_tire_shape_view.ground_depth_positive_meters");
RG_STATIC_ASSERT(offsetof(rg_tire_shape_view, rim_radius_meters) == 188, "rg_tire_shape_view.rim_radius_meters");
RG_STATIC_ASSERT(sizeof(rg_tire_shapes4) == 768, "rg_tire_shapes4");
RG_STATIC_ASSERT(offsetof(rg_tire_shapes4, items) == 0, "rg_tire_shapes4.items");
RG_STATIC_ASSERT(sizeof(rg_tire_emission_view) == 56, "rg_tire_emission_view");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, rubber_smoke_kg) == 0, "rg_tire_emission_view.rubber_smoke_kg");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, steam_kg) == 8, "rg_tire_emission_view.steam_kg");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, water_spray_kg) == 16, "rg_tire_emission_view.water_spray_kg");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, soil_dust_kg) == 24, "rg_tire_emission_view.soil_dust_kg");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, soil_debris_kg) == 32, "rg_tire_emission_view.soil_debris_kg");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, ejection_velocity) == 40, "rg_tire_emission_view.ejection_velocity");
RG_STATIC_ASSERT(offsetof(rg_tire_emission_view, surface) == 52, "rg_tire_emission_view.surface");
RG_STATIC_ASSERT(sizeof(rg_tire_emissions4) == 224, "rg_tire_emissions4");
RG_STATIC_ASSERT(offsetof(rg_tire_emissions4, items) == 0, "rg_tire_emissions4.items");
RG_STATIC_ASSERT(sizeof(rg_tyres_view) == 1880, "rg_tyres_view");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, temperature_c) == 0, "rg_tyres_view.temperature_c");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, pressure_bar) == 16, "rg_tyres_view.pressure_bar");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, wear01) == 32, "rg_tyres_view.wear01");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, brake_disc_temperature_c) == 48, "rg_tyres_view.brake_disc_temperature_c");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, optimal_temperature_c) == 64, "rg_tyres_view.optimal_temperature_c");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, flat_spot_depth_mm) == 80, "rg_tyres_view.flat_spot_depth_mm");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, presence) == 96, "rg_tyres_view.presence");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, cells) == 100, "rg_tyres_view.cells");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, shapes) == 868, "rg_tyres_view.shapes");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, emissions) == 1636, "rg_tyres_view.emissions");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, aero_count) == 1860, "rg_tyres_view.aero_count");
RG_STATIC_ASSERT(offsetof(rg_tyres_view, aero_openings) == 1864, "rg_tyres_view.aero_openings");
RG_STATIC_ASSERT(sizeof(rg_dashboard_values29) == 116, "rg_dashboard_values29");
RG_STATIC_ASSERT(offsetof(rg_dashboard_values29, items) == 0, "rg_dashboard_values29.items");
RG_STATIC_ASSERT(sizeof(rg_dashboard_view) == 124, "rg_dashboard_view");
RG_STATIC_ASSERT(offsetof(rg_dashboard_view, values) == 0, "rg_dashboard_view.values");
RG_STATIC_ASSERT(offsetof(rg_dashboard_view, available_mask) == 116, "rg_dashboard_view.available_mask");
RG_STATIC_ASSERT(sizeof(rg_stage_view) == 44, "rg_stage_view");
RG_STATIC_ASSERT(offsetof(rg_stage_view, elapsed_seconds) == 0, "rg_stage_view.elapsed_seconds");
RG_STATIC_ASSERT(offsetof(rg_stage_view, delta_seconds) == 8, "rg_stage_view.delta_seconds");
RG_STATIC_ASSERT(offsetof(rg_stage_view, best_seconds) == 16, "rg_stage_view.best_seconds");
RG_STATIC_ASSERT(offsetof(rg_stage_view, progress01) == 24, "rg_stage_view.progress01");
RG_STATIC_ASSERT(offsetof(rg_stage_view, checkpoints_passed) == 28, "rg_stage_view.checkpoints_passed");
RG_STATIC_ASSERT(offsetof(rg_stage_view, checkpoint_count) == 32, "rg_stage_view.checkpoint_count");
RG_STATIC_ASSERT(offsetof(rg_stage_view, state) == 36, "rg_stage_view.state");
RG_STATIC_ASSERT(offsetof(rg_stage_view, flags) == 40, "rg_stage_view.flags");
RG_STATIC_ASSERT(offsetof(rg_stage_view, has_delta) == 41, "rg_stage_view.has_delta");
RG_STATIC_ASSERT(offsetof(rg_stage_view, has_best) == 42, "rg_stage_view.has_best");
RG_STATIC_ASSERT(sizeof(rg_damage_weights10) == 40, "rg_damage_weights10");
RG_STATIC_ASSERT(offsetof(rg_damage_weights10, items) == 0, "rg_damage_weights10.items");
RG_STATIC_ASSERT(sizeof(rg_damage_view) == 100, "rg_damage_view");
RG_STATIC_ASSERT(offsetof(rg_damage_view, crush_meters) == 0, "rg_damage_view.crush_meters");
RG_STATIC_ASSERT(offsetof(rg_damage_view, engine_damage01) == 40, "rg_damage_view.engine_damage01");
RG_STATIC_ASSERT(offsetof(rg_damage_view, coolant_fraction01) == 44, "rg_damage_view.coolant_fraction01");
RG_STATIC_ASSERT(offsetof(rg_damage_view, rack_offset_rad) == 48, "rg_damage_view.rack_offset_rad");
RG_STATIC_ASSERT(offsetof(rg_damage_view, broken_wheel_mask) == 52, "rg_damage_view.broken_wheel_mask");
RG_STATIC_ASSERT(offsetof(rg_damage_view, splitter_detached) == 53, "rg_damage_view.splitter_detached");
RG_STATIC_ASSERT(offsetof(rg_damage_view, wing_detached) == 54, "rg_damage_view.wing_detached");
RG_STATIC_ASSERT(offsetof(rg_damage_view, engine_seized) == 55, "rg_damage_view.engine_seized");
RG_STATIC_ASSERT(offsetof(rg_damage_view, damage_warning) == 56, "rg_damage_view.damage_warning");
RG_STATIC_ASSERT(offsetof(rg_damage_view, zone_weight01) == 60, "rg_damage_view.zone_weight01");
RG_STATIC_ASSERT(sizeof(rg_wipers_view) == 52, "rg_wipers_view");
RG_STATIC_ASSERT(offsetof(rg_wipers_view, blade_count) == 0, "rg_wipers_view.blade_count");
RG_STATIC_ASSERT(offsetof(rg_wipers_view, yaw_rad) == 4, "rg_wipers_view.yaw_rad");
RG_STATIC_ASSERT(offsetof(rg_wipers_view, drive_angles_rad) == 20, "rg_wipers_view.drive_angles_rad");
RG_STATIC_ASSERT(offsetof(rg_wipers_view, lift_rad) == 36, "rg_wipers_view.lift_rad");
RG_STATIC_ASSERT(sizeof(rg_camera_view) == 72, "rg_camera_view");
RG_STATIC_ASSERT(offsetof(rg_camera_view, pose) == 0, "rg_camera_view.pose");
RG_STATIC_ASSERT(offsetof(rg_camera_view, fov_degrees) == 28, "rg_camera_view.fov_degrees");
RG_STATIC_ASSERT(offsetof(rg_camera_view, view_index) == 32, "rg_camera_view.view_index");
RG_STATIC_ASSERT(offsetof(rg_camera_view, seat_forward_meters) == 36, "rg_camera_view.seat_forward_meters");
RG_STATIC_ASSERT(offsetof(rg_camera_view, seat_up_meters) == 40, "rg_camera_view.seat_up_meters");
RG_STATIC_ASSERT(offsetof(rg_camera_view, free_active) == 44, "rg_camera_view.free_active");
RG_STATIC_ASSERT(offsetof(rg_camera_view, free_flying) == 45, "rg_camera_view.free_flying");
RG_STATIC_ASSERT(offsetof(rg_camera_view, looking_back) == 46, "rg_camera_view.looking_back");
RG_STATIC_ASSERT(offsetof(rg_camera_view, free_distance_meters) == 48, "rg_camera_view.free_distance_meters");
RG_STATIC_ASSERT(offsetof(rg_camera_view, free_elevation_degrees) == 52, "rg_camera_view.free_elevation_degrees");
RG_STATIC_ASSERT(offsetof(rg_camera_view, free_pivot) == 56, "rg_camera_view.free_pivot");
RG_STATIC_ASSERT(offsetof(rg_camera_view, replay_shot) == 68, "rg_camera_view.replay_shot");
RG_STATIC_ASSERT(sizeof(rg_weather_look_view) == 36, "rg_weather_look_view");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, sun_factor) == 0, "rg_weather_look_view.sun_factor");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, ambient_energy_factor) == 4, "rg_weather_look_view.ambient_energy_factor");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, background_factor) == 8, "rg_weather_look_view.background_factor");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, ambient_color_weight) == 12, "rg_weather_look_view.ambient_color_weight");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, cloud_weight) == 16, "rg_weather_look_view.cloud_weight");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, fog_density) == 20, "rg_weather_look_view.fog_density");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, adjustment_enabled) == 24, "rg_weather_look_view.adjustment_enabled");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, adjustment_saturation) == 28, "rg_weather_look_view.adjustment_saturation");
RG_STATIC_ASSERT(offsetof(rg_weather_look_view, off_road_wetness) == 32, "rg_weather_look_view.off_road_wetness");
RG_STATIC_ASSERT(sizeof(rg_utf8_text32) == 32, "rg_utf8_text32");
RG_STATIC_ASSERT(offsetof(rg_utf8_text32, items) == 0, "rg_utf8_text32.items");
RG_STATIC_ASSERT(sizeof(rg_weather_view) == 128, "rg_weather_view");
RG_STATIC_ASSERT(offsetof(rg_weather_view, rain01) == 0, "rg_weather_view.rain01");
RG_STATIC_ASSERT(offsetof(rg_weather_view, rain_rate_mm_per_hour) == 4, "rg_weather_view.rain_rate_mm_per_hour");
RG_STATIC_ASSERT(offsetof(rg_weather_view, hud_intensity_percent) == 8, "rg_weather_view.hud_intensity_percent");
RG_STATIC_ASSERT(offsetof(rg_weather_view, look) == 12, "rg_weather_view.look");
RG_STATIC_ASSERT(offsetof(rg_weather_view, hud_trend) == 48, "rg_weather_view.hud_trend");
RG_STATIC_ASSERT(offsetof(rg_weather_view, hud_water_level) == 52, "rg_weather_view.hud_water_level");
RG_STATIC_ASSERT(offsetof(rg_weather_view, tire_compound) == 56, "rg_weather_view.tire_compound");
RG_STATIC_ASSERT(offsetof(rg_weather_view, hud_visible) == 88, "rg_weather_view.hud_visible");
RG_STATIC_ASSERT(offsetof(rg_weather_view, cloud_cover01) == 92, "rg_weather_view.cloud_cover01");
RG_STATIC_ASSERT(offsetof(rg_weather_view, air_temperature_c) == 96, "rg_weather_view.air_temperature_c");
RG_STATIC_ASSERT(offsetof(rg_weather_view, wind_velocity) == 100, "rg_weather_view.wind_velocity");
RG_STATIC_ASSERT(offsetof(rg_weather_view, wind_mean_mps) == 112, "rg_weather_view.wind_mean_mps");
RG_STATIC_ASSERT(offsetof(rg_weather_view, wind_scroll_meters) == 116, "rg_weather_view.wind_scroll_meters");
RG_STATIC_ASSERT(sizeof(rg_replay_view) == 32, "rg_replay_view");
RG_STATIC_ASSERT(offsetof(rg_replay_view, active) == 0, "rg_replay_view.active");
RG_STATIC_ASSERT(offsetof(rg_replay_view, user_paused) == 1, "rg_replay_view.user_paused");
RG_STATIC_ASSERT(offsetof(rg_replay_view, ended) == 2, "rg_replay_view.ended");
RG_STATIC_ASSERT(offsetof(rg_replay_view, awaiting_start) == 3, "rg_replay_view.awaiting_start");
RG_STATIC_ASSERT(offsetof(rg_replay_view, time_scale) == 4, "rg_replay_view.time_scale");
RG_STATIC_ASSERT(offsetof(rg_replay_view, latest_tick) == 12, "rg_replay_view.latest_tick");
RG_STATIC_ASSERT(offsetof(rg_replay_view, simulation_seconds) == 20, "rg_replay_view.simulation_seconds");
RG_STATIC_ASSERT(offsetof(rg_replay_view, stage_progress) == 28, "rg_replay_view.stage_progress");
RG_STATIC_ASSERT(sizeof(rg_inputs_view) == 28, "rg_inputs_view");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, steering_wheel_radians) == 0, "rg_inputs_view.steering_wheel_radians");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, steering01) == 4, "rg_inputs_view.steering01");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, throttle01) == 8, "rg_inputs_view.throttle01");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, brake01) == 12, "rg_inputs_view.brake01");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, clutch01) == 16, "rg_inputs_view.clutch01");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, handbrake01) == 20, "rg_inputs_view.handbrake01");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, input_hud_visible) == 24, "rg_inputs_view.input_hud_visible");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, suspension_hub_visible) == 25, "rg_inputs_view.suspension_hub_visible");
RG_STATIC_ASSERT(offsetof(rg_inputs_view, tyres_hud_visible) == 26, "rg_inputs_view.tyres_hud_visible");
RG_STATIC_ASSERT(sizeof(rg_ground_view) == 12, "rg_ground_view");
RG_STATIC_ASSERT(offsetof(rg_ground_view, skid_point_count) == 0, "rg_ground_view.skid_point_count");
RG_STATIC_ASSERT(offsetof(rg_ground_view, rubber_revision) == 4, "rg_ground_view.rubber_revision");
RG_STATIC_ASSERT(offsetof(rg_ground_view, water_revision) == 8, "rg_ground_view.water_revision");
RG_STATIC_ASSERT(sizeof(rg_health_view) == 12, "rg_health_view");
RG_STATIC_ASSERT(offsetof(rg_health_view, faulted) == 0, "rg_health_view.faulted");
RG_STATIC_ASSERT(offsetof(rg_health_view, fault_tick) == 4, "rg_health_view.fault_tick");
RG_STATIC_ASSERT(sizeof(rg_opponent_wheel) == 12, "rg_opponent_wheel");
RG_STATIC_ASSERT(offsetof(rg_opponent_wheel, spin_rad) == 0, "rg_opponent_wheel.spin_rad");
RG_STATIC_ASSERT(offsetof(rg_opponent_wheel, steer_rad) == 4, "rg_opponent_wheel.steer_rad");
RG_STATIC_ASSERT(offsetof(rg_opponent_wheel, suspension_meters) == 8, "rg_opponent_wheel.suspension_meters");
RG_STATIC_ASSERT(sizeof(rg_opponent_wheels) == 48, "rg_opponent_wheels");
RG_STATIC_ASSERT(offsetof(rg_opponent_wheels, items) == 0, "rg_opponent_wheels.items");
RG_STATIC_ASSERT(sizeof(rg_opponent_view) == 76, "rg_opponent_view");
RG_STATIC_ASSERT(offsetof(rg_opponent_view, body) == 0, "rg_opponent_view.body");
RG_STATIC_ASSERT(offsetof(rg_opponent_view, wheels) == 28, "rg_opponent_view.wheels");
RG_STATIC_ASSERT(sizeof(rg_opponent_views) == 2356, "rg_opponent_views");
RG_STATIC_ASSERT(offsetof(rg_opponent_views, items) == 0, "rg_opponent_views.items");
RG_STATIC_ASSERT(sizeof(rg_spray_wheel_view) == 8, "rg_spray_wheel_view");
RG_STATIC_ASSERT(offsetof(rg_spray_wheel_view, bow_kg_per_s) == 0, "rg_spray_wheel_view.bow_kg_per_s");
RG_STATIC_ASSERT(offsetof(rg_spray_wheel_view, jet_kg_per_s) == 4, "rg_spray_wheel_view.jet_kg_per_s");
RG_STATIC_ASSERT(sizeof(rg_spray_wheel_views) == 32, "rg_spray_wheel_views");
RG_STATIC_ASSERT(offsetof(rg_spray_wheel_views, items) == 0, "rg_spray_wheel_views.items");
RG_STATIC_ASSERT(sizeof(rg_spray_car_view) == 44, "rg_spray_car_view");
RG_STATIC_ASSERT(offsetof(rg_spray_car_view, wheels) == 0, "rg_spray_car_view.wheels");
RG_STATIC_ASSERT(offsetof(rg_spray_car_view, velocity) == 32, "rg_spray_car_view.velocity");
RG_STATIC_ASSERT(sizeof(rg_spray_car_views) == 1408, "rg_spray_car_views");
RG_STATIC_ASSERT(offsetof(rg_spray_car_views, items) == 0, "rg_spray_car_views.items");
RG_STATIC_ASSERT(sizeof(rg_spray_puff_view) == 24, "rg_spray_puff_view");
RG_STATIC_ASSERT(offsetof(rg_spray_puff_view, position) == 0, "rg_spray_puff_view.position");
RG_STATIC_ASSERT(offsetof(rg_spray_puff_view, radius_meters) == 12, "rg_spray_puff_view.radius_meters");
RG_STATIC_ASSERT(offsetof(rg_spray_puff_view, optical_depth) == 16, "rg_spray_puff_view.optical_depth");
RG_STATIC_ASSERT(offsetof(rg_spray_puff_view, car) == 20, "rg_spray_puff_view.car");
RG_STATIC_ASSERT(sizeof(rg_spray_puff_views) == 12288, "rg_spray_puff_views");
RG_STATIC_ASSERT(offsetof(rg_spray_puff_views, items) == 0, "rg_spray_puff_views.items");
RG_STATIC_ASSERT(sizeof(rg_ffb_view) == 100, "rg_ffb_view");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, simulation_hz) == 0, "rg_ffb_view.simulation_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, feedback_hz) == 4, "rg_ffb_view.feedback_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, effective_feedback_hz) == 8, "rg_ffb_view.effective_feedback_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, loop_state) == 12, "rg_ffb_view.loop_state");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, requested_hz) == 16, "rg_ffb_view.requested_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, achieved_hz) == 20, "rg_ffb_view.achieved_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, achieved_batch_hz) == 24, "rg_ffb_view.achieved_batch_hz");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, average_calculation_ms) == 28, "rg_ffb_view.average_calculation_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, max_calculation_ms) == 32, "rg_ffb_view.max_calculation_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, average_lateness_ms) == 36, "rg_ffb_view.average_lateness_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, max_lateness_ms) == 40, "rg_ffb_view.max_lateness_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, publish_to_send_average_ms) == 44, "rg_ffb_view.publish_to_send_average_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, publish_to_send_max_ms) == 48, "rg_ffb_view.publish_to_send_max_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, over_budget_batches) == 52, "rg_ffb_view.over_budget_batches");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, catch_up_batches) == 56, "rg_ffb_view.catch_up_batches");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, dropped_batches) == 60, "rg_ffb_view.dropped_batches");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_physics_average_ms) == 64, "rg_ffb_view.wheel_to_physics_average_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_physics_p99_ms) == 68, "rg_ffb_view.wheel_to_physics_p99_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_physics_max_ms) == 72, "rg_ffb_view.wheel_to_physics_max_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_torque_average_ms) == 76, "rg_ffb_view.wheel_to_torque_average_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_torque_p99_ms) == 80, "rg_ffb_view.wheel_to_torque_p99_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_torque_max_ms) == 84, "rg_ffb_view.wheel_to_torque_max_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_image_average_ms) == 88, "rg_ffb_view.wheel_to_image_average_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_image_p99_ms) == 92, "rg_ffb_view.wheel_to_image_p99_ms");
RG_STATIC_ASSERT(offsetof(rg_ffb_view, wheel_to_image_max_ms) == 96, "rg_ffb_view.wheel_to_image_max_ms");
RG_STATIC_ASSERT(sizeof(rg_utf8_text128) == 128, "rg_utf8_text128");
RG_STATIC_ASSERT(offsetof(rg_utf8_text128, items) == 0, "rg_utf8_text128.items");
RG_STATIC_ASSERT(sizeof(rg_hud_color_f) == 16, "rg_hud_color_f");
RG_STATIC_ASSERT(offsetof(rg_hud_color_f, r) == 0, "rg_hud_color_f.r");
RG_STATIC_ASSERT(offsetof(rg_hud_color_f, g) == 4, "rg_hud_color_f.g");
RG_STATIC_ASSERT(offsetof(rg_hud_color_f, b) == 8, "rg_hud_color_f.b");
RG_STATIC_ASSERT(offsetof(rg_hud_color_f, energy) == 12, "rg_hud_color_f.energy");
RG_STATIC_ASSERT(sizeof(rg_disc_glow4) == 64, "rg_disc_glow4");
RG_STATIC_ASSERT(offsetof(rg_disc_glow4, items) == 0, "rg_disc_glow4.items");
RG_STATIC_ASSERT(sizeof(rg_water_film_view) == 32, "rg_water_film_view");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, accel_x_mps2) == 0, "rg_water_film_view.accel_x_mps2");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, accel_y_mps2) == 4, "rg_water_film_view.accel_y_mps2");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, dt) == 8, "rg_water_film_view.dt");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, wet) == 12, "rg_water_film_view.wet");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, rain_gain) == 16, "rg_water_film_view.rain_gain");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, flow_gain) == 20, "rg_water_film_view.flow_gain");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, merge_gain) == 24, "rg_water_film_view.merge_gain");
RG_STATIC_ASSERT(offsetof(rg_water_film_view, clear_film) == 28, "rg_water_film_view.clear_film");
RG_STATIC_ASSERT(sizeof(rg_vehicle_surface_view) == 128, "rg_vehicle_surface_view");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, spray) == 0, "rg_vehicle_surface_view.spray");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, front) == 4, "rg_vehicle_surface_view.front");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, top) == 8, "rg_vehicle_surface_view.top");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, wet) == 12, "rg_vehicle_surface_view.wet");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, dust) == 16, "rg_vehicle_surface_view.dust");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, scratch) == 20, "rg_vehicle_surface_view.scratch");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, bugs) == 24, "rg_vehicle_surface_view.bugs");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, rubber) == 28, "rg_vehicle_surface_view.rubber");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, disc_glow) == 32, "rg_vehicle_surface_view.disc_glow");
RG_STATIC_ASSERT(offsetof(rg_vehicle_surface_view, water_film) == 96, "rg_vehicle_surface_view.water_film");
RG_STATIC_ASSERT(sizeof(rg_utf8_text64) == 64, "rg_utf8_text64");
RG_STATIC_ASSERT(offsetof(rg_utf8_text64, items) == 0, "rg_utf8_text64.items");
RG_STATIC_ASSERT(sizeof(rg_hud_color) == 4, "rg_hud_color");
RG_STATIC_ASSERT(offsetof(rg_hud_color, r) == 0, "rg_hud_color.r");
RG_STATIC_ASSERT(offsetof(rg_hud_color, g) == 1, "rg_hud_color.g");
RG_STATIC_ASSERT(offsetof(rg_hud_color, b) == 2, "rg_hud_color.b");
RG_STATIC_ASSERT(offsetof(rg_hud_color, a) == 3, "rg_hud_color.a");
RG_STATIC_ASSERT(sizeof(rg_hud_color4) == 16, "rg_hud_color4");
RG_STATIC_ASSERT(offsetof(rg_hud_color4, items) == 0, "rg_hud_color4.items");
RG_STATIC_ASSERT(sizeof(rg_hud_tire_bands) == 48, "rg_hud_tire_bands");
RG_STATIC_ASSERT(offsetof(rg_hud_tire_bands, items) == 0, "rg_hud_tire_bands.items");
RG_STATIC_ASSERT(sizeof(rg_hud_view) == 588, "rg_hud_view");
RG_STATIC_ASSERT(offsetof(rg_hud_view, speed) == 0, "rg_hud_view.speed");
RG_STATIC_ASSERT(offsetof(rg_hud_view, rpm) == 32, "rg_hud_view.rpm");
RG_STATIC_ASSERT(offsetof(rg_hud_view, gear) == 64, "rg_hud_view.gear");
RG_STATIC_ASSERT(offsetof(rg_hud_view, steering) == 96, "rg_hud_view.steering");
RG_STATIC_ASSERT(offsetof(rg_hud_view, road_wheels) == 128, "rg_hud_view.road_wheels");
RG_STATIC_ASSERT(offsetof(rg_hud_view, fuel) == 160, "rg_hud_view.fuel");
RG_STATIC_ASSERT(offsetof(rg_hud_view, stage) == 192, "rg_hud_view.stage");
RG_STATIC_ASSERT(offsetof(rg_hud_view, weather) == 256, "rg_hud_view.weather");
RG_STATIC_ASSERT(offsetof(rg_hud_view, fuel_color) == 320, "rg_hud_view.fuel_color");
RG_STATIC_ASSERT(offsetof(rg_hud_view, steering_fraction) == 324, "rg_hud_view.steering_fraction");
RG_STATIC_ASSERT(offsetof(rg_hud_view, weather_visible) == 328, "rg_hud_view.weather_visible");
RG_STATIC_ASSERT(offsetof(rg_hud_view, tire_tiles) == 329, "rg_hud_view.tire_tiles");
RG_STATIC_ASSERT(offsetof(rg_hud_view, tire_bands) == 345, "rg_hud_view.tire_bands");
RG_STATIC_ASSERT(offsetof(rg_hud_view, replay_status) == 393, "rg_hud_view.replay_status");
RG_STATIC_ASSERT(offsetof(rg_hud_view, replay_warning) == 457, "rg_hud_view.replay_warning");
RG_STATIC_ASSERT(offsetof(rg_hud_view, replay_help) == 521, "rg_hud_view.replay_help");
RG_STATIC_ASSERT(offsetof(rg_hud_view, replay_ended) == 585, "rg_hud_view.replay_ended");
RG_STATIC_ASSERT(sizeof(rg_utf8_text16) == 16, "rg_utf8_text16");
RG_STATIC_ASSERT(offsetof(rg_utf8_text16, items) == 0, "rg_utf8_text16.items");
RG_STATIC_ASSERT(sizeof(rg_dash_slot_view) == 28, "rg_dash_slot_view");
RG_STATIC_ASSERT(offsetof(rg_dash_slot_view, text) == 0, "rg_dash_slot_view.text");
RG_STATIC_ASSERT(offsetof(rg_dash_slot_view, color) == 16, "rg_dash_slot_view.color");
RG_STATIC_ASSERT(offsetof(rg_dash_slot_view, value) == 20, "rg_dash_slot_view.value");
RG_STATIC_ASSERT(offsetof(rg_dash_slot_view, present) == 24, "rg_dash_slot_view.present");
RG_STATIC_ASSERT(sizeof(rg_dash_slots) == 896, "rg_dash_slots");
RG_STATIC_ASSERT(offsetof(rg_dash_slots, items) == 0, "rg_dash_slots.items");
RG_STATIC_ASSERT(sizeof(rg_dash_wheel_view) == 68, "rg_dash_wheel_view");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, temp) == 0, "rg_dash_wheel_view.temp");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, pressure) == 16, "rg_dash_wheel_view.pressure");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, brake) == 32, "rg_dash_wheel_view.brake");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, temp_color) == 48, "rg_dash_wheel_view.temp_color");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, brake_color) == 52, "rg_dash_wheel_view.brake_color");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, wear_color) == 56, "rg_dash_wheel_view.wear_color");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, wear_bar01) == 60, "rg_dash_wheel_view.wear_bar01");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, wear_present) == 64, "rg_dash_wheel_view.wear_present");
RG_STATIC_ASSERT(offsetof(rg_dash_wheel_view, flat_spot) == 65, "rg_dash_wheel_view.flat_spot");
RG_STATIC_ASSERT(sizeof(rg_dash_wheels) == 272, "rg_dash_wheels");
RG_STATIC_ASSERT(offsetof(rg_dash_wheels, items) == 0, "rg_dash_wheels.items");
RG_STATIC_ASSERT(sizeof(rg_dash_led_view) == 20, "rg_dash_led_view");
RG_STATIC_ASSERT(offsetof(rg_dash_led_view, r) == 0, "rg_dash_led_view.r");
RG_STATIC_ASSERT(offsetof(rg_dash_led_view, g) == 4, "rg_dash_led_view.g");
RG_STATIC_ASSERT(offsetof(rg_dash_led_view, b) == 8, "rg_dash_led_view.b");
RG_STATIC_ASSERT(offsetof(rg_dash_led_view, intensity) == 12, "rg_dash_led_view.intensity");
RG_STATIC_ASSERT(offsetof(rg_dash_led_view, lit) == 16, "rg_dash_led_view.lit");
RG_STATIC_ASSERT(sizeof(rg_dash_leds) == 640, "rg_dash_leds");
RG_STATIC_ASSERT(offsetof(rg_dash_leds, items) == 0, "rg_dash_leds.items");
RG_STATIC_ASSERT(sizeof(rg_dash_element_view) == 68, "rg_dash_element_view");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, text) == 0, "rg_dash_element_view.text");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, color) == 32, "rg_dash_element_view.color");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, secondary) == 36, "rg_dash_element_view.secondary");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, value) == 40, "rg_dash_element_view.value");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, offset_x) == 44, "rg_dash_element_view.offset_x");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, offset_y) == 48, "rg_dash_element_view.offset_y");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, scale) == 52, "rg_dash_element_view.scale");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, rotation_degrees) == 56, "rg_dash_element_view.rotation_degrees");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, opacity) == 60, "rg_dash_element_view.opacity");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, frame) == 64, "rg_dash_element_view.frame");
RG_STATIC_ASSERT(offsetof(rg_dash_element_view, visible) == 66, "rg_dash_element_view.visible");
RG_STATIC_ASSERT(sizeof(rg_dash_elements) == 10880, "rg_dash_elements");
RG_STATIC_ASSERT(offsetof(rg_dash_elements, items) == 0, "rg_dash_elements.items");
RG_STATIC_ASSERT(sizeof(rg_dashboard_screen_view) == 12704, "rg_dashboard_screen_view");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, page) == 0, "rg_dashboard_screen_view.page");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, page_count) == 1, "rg_dashboard_screen_view.page_count");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, slots) == 4, "rg_dashboard_screen_view.slots");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, delta_seconds) == 900, "rg_dashboard_screen_view.delta_seconds");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, delta_present) == 904, "rg_dashboard_screen_view.delta_present");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, wheels) == 908, "rg_dashboard_screen_view.wheels");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, lights) == 1180, "rg_dashboard_screen_view.lights");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, light_count) == 1820, "rg_dashboard_screen_view.light_count");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, lap_timer_page) == 1821, "rg_dashboard_screen_view.lap_timer_page");
RG_STATIC_ASSERT(offsetof(rg_dashboard_screen_view, elements) == 1824, "rg_dashboard_screen_view.elements");
RG_STATIC_ASSERT(sizeof(rg_weather_fx_view) == 44, "rg_weather_fx_view");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, cloud_offset_meters) == 0, "rg_weather_fx_view.cloud_offset_meters");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, cloud_cover01) == 8, "rg_weather_fx_view.cloud_cover01");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, heat_haze01) == 12, "rg_weather_fx_view.heat_haze01");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, rain_amount01) == 16, "rg_weather_fx_view.rain_amount01");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, rain_lifetime_seconds) == 20, "rg_weather_fx_view.rain_lifetime_seconds");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, rain_streak_meters) == 24, "rg_weather_fx_view.rain_streak_meters");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, camera_air_velocity) == 28, "rg_weather_fx_view.camera_air_velocity");
RG_STATIC_ASSERT(offsetof(rg_weather_fx_view, camera_sheltered01) == 40, "rg_weather_fx_view.camera_sheltered01");
RG_STATIC_ASSERT(sizeof(rg_emission_spawn_view) == 14, "rg_emission_spawn_view");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, smoke) == 0, "rg_emission_spawn_view.smoke");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, steam) == 2, "rg_emission_spawn_view.steam");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, dust) == 4, "rg_emission_spawn_view.dust");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, debris) == 6, "rg_emission_spawn_view.debris");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, grass) == 8, "rg_emission_spawn_view.grass");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, sheets) == 10, "rg_emission_spawn_view.sheets");
RG_STATIC_ASSERT(offsetof(rg_emission_spawn_view, clods) == 12, "rg_emission_spawn_view.clods");
RG_STATIC_ASSERT(sizeof(rg_emission_spawns4) == 56, "rg_emission_spawns4");
RG_STATIC_ASSERT(offsetof(rg_emission_spawns4, items) == 0, "rg_emission_spawns4.items");
RG_STATIC_ASSERT(sizeof(rg_soil_style_view) == 12, "rg_soil_style_view");
RG_STATIC_ASSERT(offsetof(rg_soil_style_view, grain_kg) == 0, "rg_soil_style_view.grain_kg");
RG_STATIC_ASSERT(offsetof(rg_soil_style_view, size_meters) == 4, "rg_soil_style_view.size_meters");
RG_STATIC_ASSERT(offsetof(rg_soil_style_view, grass_grain_kg) == 8, "rg_soil_style_view.grass_grain_kg");
RG_STATIC_ASSERT(sizeof(rg_soil_style4) == 48, "rg_soil_style4");
RG_STATIC_ASSERT(offsetof(rg_soil_style4, items) == 0, "rg_soil_style4.items");
RG_STATIC_ASSERT(sizeof(rg_spray_spawns) == 256, "rg_spray_spawns");
RG_STATIC_ASSERT(offsetof(rg_spray_spawns, items) == 0, "rg_spray_spawns.items");
RG_STATIC_ASSERT(sizeof(rg_effects_view) == 636, "rg_effects_view");
RG_STATIC_ASSERT(offsetof(rg_effects_view, spawns) == 0, "rg_effects_view.spawns");
RG_STATIC_ASSERT(offsetof(rg_effects_view, styles) == 56, "rg_effects_view.styles");
RG_STATIC_ASSERT(offsetof(rg_effects_view, spray_puff_spawn) == 104, "rg_effects_view.spray_puff_spawn");
RG_STATIC_ASSERT(offsetof(rg_effects_view, grass_damage_revision) == 108, "rg_effects_view.grass_damage_revision");
RG_STATIC_ASSERT(offsetof(rg_effects_view, soil_rut_revision) == 112, "rg_effects_view.soil_rut_revision");
RG_STATIC_ASSERT(offsetof(rg_effects_view, ground_field_origin_meters) == 116, "rg_effects_view.ground_field_origin_meters");
RG_STATIC_ASSERT(offsetof(rg_effects_view, spray_bow_spawns) == 124, "rg_effects_view.spray_bow_spawns");
RG_STATIC_ASSERT(offsetof(rg_effects_view, spray_jet_spawns) == 380, "rg_effects_view.spray_jet_spawns");
RG_STATIC_ASSERT(sizeof(rg_driver_motion_view) == 32, "rg_driver_motion_view");
RG_STATIC_ASSERT(offsetof(rg_driver_motion_view, torso_offset_meters) == 0, "rg_driver_motion_view.torso_offset_meters");
RG_STATIC_ASSERT(offsetof(rg_driver_motion_view, head_offset_meters) == 12, "rg_driver_motion_view.head_offset_meters");
RG_STATIC_ASSERT(offsetof(rg_driver_motion_view, head_pitch_rad) == 24, "rg_driver_motion_view.head_pitch_rad");
RG_STATIC_ASSERT(offsetof(rg_driver_motion_view, head_roll_rad) == 28, "rg_driver_motion_view.head_roll_rad");
RG_STATIC_ASSERT(sizeof(rg_mirror_setting_view) == 12, "rg_mirror_setting_view");
RG_STATIC_ASSERT(offsetof(rg_mirror_setting_view, yaw_degrees) == 0, "rg_mirror_setting_view.yaw_degrees");
RG_STATIC_ASSERT(offsetof(rg_mirror_setting_view, pitch_degrees) == 4, "rg_mirror_setting_view.pitch_degrees");
RG_STATIC_ASSERT(offsetof(rg_mirror_setting_view, custom) == 8, "rg_mirror_setting_view.custom");
RG_STATIC_ASSERT(sizeof(rg_mirror_settings4) == 48, "rg_mirror_settings4");
RG_STATIC_ASSERT(offsetof(rg_mirror_settings4, items) == 0, "rg_mirror_settings4.items");
RG_STATIC_ASSERT(sizeof(rg_view_settings_view) == 52, "rg_view_settings_view");
RG_STATIC_ASSERT(offsetof(rg_view_settings_view, view_motion_percent) == 0, "rg_view_settings_view.view_motion_percent");
RG_STATIC_ASSERT(offsetof(rg_view_settings_view, mirrors) == 4, "rg_view_settings_view.mirrors");
RG_STATIC_ASSERT(sizeof(rg_keychain_view) == 68, "rg_keychain_view");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, position_meters) == 0, "rg_keychain_view.position_meters");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, velocity_mps) == 12, "rg_keychain_view.velocity_mps");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, twist_rad) == 24, "rg_keychain_view.twist_rad");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, squash) == 28, "rg_keychain_view.squash");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, length_meters) == 32, "rg_keychain_view.length_meters");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, direction) == 36, "rg_keychain_view.direction");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, axis_x) == 48, "rg_keychain_view.axis_x");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, slackness) == 60, "rg_keychain_view.slackness");
RG_STATIC_ASSERT(offsetof(rg_keychain_view, loop_distance_meters) == 64, "rg_keychain_view.loop_distance_meters");
RG_STATIC_ASSERT(sizeof(rg_opponent_extra_view) == 64, "rg_opponent_extra_view");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, spray) == 0, "rg_opponent_extra_view.spray");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, front) == 4, "rg_opponent_extra_view.front");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, top) == 8, "rg_opponent_extra_view.top");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, wet) == 12, "rg_opponent_extra_view.wet");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, dust) == 16, "rg_opponent_extra_view.dust");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, zone_weight01) == 20, "rg_opponent_extra_view.zone_weight01");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, broken_wheel_mask) == 60, "rg_opponent_extra_view.broken_wheel_mask");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, splitter_detached) == 61, "rg_opponent_extra_view.splitter_detached");
RG_STATIC_ASSERT(offsetof(rg_opponent_extra_view, wing_detached) == 62, "rg_opponent_extra_view.wing_detached");
RG_STATIC_ASSERT(sizeof(rg_opponent_extras) == 1984, "rg_opponent_extras");
RG_STATIC_ASSERT(offsetof(rg_opponent_extras, items) == 0, "rg_opponent_extras.items");
RG_STATIC_ASSERT(sizeof(rg_scatter_view) == 16, "rg_scatter_view");
RG_STATIC_ASSERT(offsetof(rg_scatter_view, revision) == 0, "rg_scatter_view.revision");
RG_STATIC_ASSERT(offsetof(rg_scatter_view, chunk_count) == 4, "rg_scatter_view.chunk_count");
RG_STATIC_ASSERT(offsetof(rg_scatter_view, marble_count) == 8, "rg_scatter_view.marble_count");
RG_STATIC_ASSERT(offsetof(rg_scatter_view, debris_count) == 12, "rg_scatter_view.debris_count");
RG_STATIC_ASSERT(sizeof(rg_window_net_view) == 16, "rg_window_net_view");
RG_STATIC_ASSERT(offsetof(rg_window_net_view, center_offset_meters) == 0, "rg_window_net_view.center_offset_meters");
RG_STATIC_ASSERT(offsetof(rg_window_net_view, ripple_meters) == 12, "rg_window_net_view.ripple_meters");
RG_STATIC_ASSERT(sizeof(rg_body_anchors_view) == 28, "rg_body_anchors_view");
RG_STATIC_ASSERT(offsetof(rg_body_anchors_view, hood) == 0, "rg_body_anchors_view.hood");
RG_STATIC_ASSERT(offsetof(rg_body_anchors_view, rear) == 12, "rg_body_anchors_view.rear");
RG_STATIC_ASSERT(offsetof(rg_body_anchors_view, valid) == 24, "rg_body_anchors_view.valid");
RG_STATIC_ASSERT(sizeof(rg_wake_car) == 28, "rg_wake_car");
RG_STATIC_ASSERT(offsetof(rg_wake_car, position) == 0, "rg_wake_car.position");
RG_STATIC_ASSERT(offsetof(rg_wake_car, speed) == 12, "rg_wake_car.speed");
RG_STATIC_ASSERT(offsetof(rg_wake_car, direction) == 16, "rg_wake_car.direction");
RG_STATIC_ASSERT(sizeof(rg_wake_cars) == 224, "rg_wake_cars");
RG_STATIC_ASSERT(offsetof(rg_wake_cars, items) == 0, "rg_wake_cars.items");
RG_STATIC_ASSERT(sizeof(rg_wake_view) == 228, "rg_wake_view");
RG_STATIC_ASSERT(offsetof(rg_wake_view, count) == 0, "rg_wake_view.count");
RG_STATIC_ASSERT(offsetof(rg_wake_view, cars) == 4, "rg_wake_view.cars");
RG_STATIC_ASSERT(sizeof(rg_sky_view) == 108, "rg_sky_view");
RG_STATIC_ASSERT(offsetof(rg_sky_view, mode) == 0, "rg_sky_view.mode");
RG_STATIC_ASSERT(offsetof(rg_sky_view, sun_direction) == 4, "rg_sky_view.sun_direction");
RG_STATIC_ASSERT(offsetof(rg_sky_view, sun_disc) == 16, "rg_sky_view.sun_disc");
RG_STATIC_ASSERT(offsetof(rg_sky_view, sun_transmittance) == 20, "rg_sky_view.sun_transmittance");
RG_STATIC_ASSERT(offsetof(rg_sky_view, sky_illuminance_rel) == 32, "rg_sky_view.sky_illuminance_rel");
RG_STATIC_ASSERT(offsetof(rg_sky_view, exposure_offset_ev) == 36, "rg_sky_view.exposure_offset_ev");
RG_STATIC_ASSERT(offsetof(rg_sky_view, moon_direction) == 40, "rg_sky_view.moon_direction");
RG_STATIC_ASSERT(offsetof(rg_sky_view, moon_disc) == 52, "rg_sky_view.moon_disc");
RG_STATIC_ASSERT(offsetof(rg_sky_view, moon_illuminance_rel) == 56, "rg_sky_view.moon_illuminance_rel");
RG_STATIC_ASSERT(offsetof(rg_sky_view, moon_surface_rel) == 60, "rg_sky_view.moon_surface_rel");
RG_STATIC_ASSERT(offsetof(rg_sky_view, moon_color) == 64, "rg_sky_view.moon_color");
RG_STATIC_ASSERT(offsetof(rg_sky_view, star_visibility) == 76, "rg_sky_view.star_visibility");
RG_STATIC_ASSERT(offsetof(rg_sky_view, celestial_rotation) == 80, "rg_sky_view.celestial_rotation");
RG_STATIC_ASSERT(offsetof(rg_sky_view, emissive_scale) == 96, "rg_sky_view.emissive_scale");
RG_STATIC_ASSERT(offsetof(rg_sky_view, track_lights_on) == 100, "rg_sky_view.track_lights_on");
RG_STATIC_ASSERT(offsetof(rg_sky_view, local_minutes) == 104, "rg_sky_view.local_minutes");
RG_STATIC_ASSERT(sizeof(rg_opponent_lamp_flags) == 31, "rg_opponent_lamp_flags");
RG_STATIC_ASSERT(offsetof(rg_opponent_lamp_flags, items) == 0, "rg_opponent_lamp_flags.items");
RG_STATIC_ASSERT(sizeof(rg_lamps_view) == 32, "rg_lamps_view");
RG_STATIC_ASSERT(offsetof(rg_lamps_view, player_flags) == 0, "rg_lamps_view.player_flags");
RG_STATIC_ASSERT(offsetof(rg_lamps_view, opponent_flags) == 1, "rg_lamps_view.opponent_flags");
RG_STATIC_ASSERT(sizeof(rg_season_factors) == 32, "rg_season_factors");
RG_STATIC_ASSERT(offsetof(rg_season_factors, items) == 0, "rg_season_factors.items");
RG_STATIC_ASSERT(sizeof(rg_season_view) == 136, "rg_season_view");
RG_STATIC_ASSERT(offsetof(rg_season_view, mode) == 0, "rg_season_view.mode");
RG_STATIC_ASSERT(offsetof(rg_season_view, grass_green01) == 4, "rg_season_view.grass_green01");
RG_STATIC_ASSERT(offsetof(rg_season_view, leaf) == 8, "rg_season_view.leaf");
RG_STATIC_ASSERT(offsetof(rg_season_view, autumn) == 40, "rg_season_view.autumn");
RG_STATIC_ASSERT(offsetof(rg_season_view, bloom) == 72, "rg_season_view.bloom");
RG_STATIC_ASSERT(offsetof(rg_season_view, spring_flush) == 104, "rg_season_view.spring_flush");
RG_STATIC_ASSERT(sizeof(rg_photo_view) == 32, "rg_photo_view");
RG_STATIC_ASSERT(offsetof(rg_photo_view, active) == 0, "rg_photo_view.active");
RG_STATIC_ASSERT(offsetof(rg_photo_view, capture_serial) == 4, "rg_photo_view.capture_serial");
RG_STATIC_ASSERT(offsetof(rg_photo_view, focal_mm) == 8, "rg_photo_view.focal_mm");
RG_STATIC_ASSERT(offsetof(rg_photo_view, f_number) == 12, "rg_photo_view.f_number");
RG_STATIC_ASSERT(offsetof(rg_photo_view, exposure_ev) == 16, "rg_photo_view.exposure_ev");
RG_STATIC_ASSERT(offsetof(rg_photo_view, focus_meters) == 20, "rg_photo_view.focus_meters");
RG_STATIC_ASSERT(offsetof(rg_photo_view, near_sharp_meters) == 24, "rg_photo_view.near_sharp_meters");
RG_STATIC_ASSERT(offsetof(rg_photo_view, far_sharp_meters) == 28, "rg_photo_view.far_sharp_meters");
RG_STATIC_ASSERT(sizeof(rg_powertrain_view) == 24, "rg_powertrain_view");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, push_to_pass_present) == 0, "rg_powertrain_view.push_to_pass_present");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, push_to_pass_active) == 1, "rg_powertrain_view.push_to_pass_active");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, hybrid_present) == 2, "rg_powertrain_view.hybrid_present");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, push_to_pass_remaining_seconds) == 4, "rg_powertrain_view.push_to_pass_remaining_seconds");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, push_to_pass_cooldown_seconds) == 8, "rg_powertrain_view.push_to_pass_cooldown_seconds");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, hybrid_energy_kj) == 12, "rg_powertrain_view.hybrid_energy_kj");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, hybrid_energy01) == 16, "rg_powertrain_view.hybrid_energy01");
RG_STATIC_ASSERT(offsetof(rg_powertrain_view, hybrid_power_kw) == 20, "rg_powertrain_view.hybrid_power_kw");
RG_STATIC_ASSERT(sizeof(rg_render_schedule_view) == 8, "rg_render_schedule_view");
RG_STATIC_ASSERT(offsetof(rg_render_schedule_view, frame) == 0, "rg_render_schedule_view.frame");
RG_STATIC_ASSERT(offsetof(rg_render_schedule_view, mirrors_due) == 4, "rg_render_schedule_view.mirrors_due");
RG_STATIC_ASSERT(offsetof(rg_render_schedule_view, probe_due) == 5, "rg_render_schedule_view.probe_due");
RG_STATIC_ASSERT(sizeof(rg_race_standing_lines) == 320, "rg_race_standing_lines");
RG_STATIC_ASSERT(offsetof(rg_race_standing_lines, items) == 0, "rg_race_standing_lines.items");
RG_STATIC_ASSERT(sizeof(rg_race_hud_view) == 523, "rg_race_hud_view");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, visible) == 0, "rg_race_hud_view.visible");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, lights_visible) == 1, "rg_race_hud_view.lights_visible");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, lights_on) == 2, "rg_race_hud_view.lights_on");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, position) == 3, "rg_race_hud_view.position");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, lap) == 19, "rg_race_hud_view.lap");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, gap_ahead) == 35, "rg_race_hud_view.gap_ahead");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, penalty) == 67, "rg_race_hud_view.penalty");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, banner) == 131, "rg_race_hud_view.banner");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, banner_color) == 195, "rg_race_hud_view.banner_color");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, banner_visible) == 199, "rg_race_hud_view.banner_visible");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, standings_visible) == 200, "rg_race_hud_view.standings_visible");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, standings_count) == 201, "rg_race_hud_view.standings_count");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, standings_highlight) == 202, "rg_race_hud_view.standings_highlight");
RG_STATIC_ASSERT(offsetof(rg_race_hud_view, standings_lines) == 203, "rg_race_hud_view.standings_lines");
RG_STATIC_ASSERT(sizeof(rg_frame_view) == 37256, "rg_frame_view");
RG_STATIC_ASSERT(offsetof(rg_frame_view, version) == 0, "rg_frame_view.version");
RG_STATIC_ASSERT(offsetof(rg_frame_view, attempt_id) == 4, "rg_frame_view.attempt_id");
RG_STATIC_ASSERT(offsetof(rg_frame_view, tick) == 8, "rg_frame_view.tick");
RG_STATIC_ASSERT(offsetof(rg_frame_view, simulated_seconds) == 16, "rg_frame_view.simulated_seconds");
RG_STATIC_ASSERT(offsetof(rg_frame_view, body) == 24, "rg_frame_view.body");
RG_STATIC_ASSERT(offsetof(rg_frame_view, wheels) == 52, "rg_frame_view.wheels");
RG_STATIC_ASSERT(offsetof(rg_frame_view, dynamics) == 228, "rg_frame_view.dynamics");
RG_STATIC_ASSERT(offsetof(rg_frame_view, tyres) == 984, "rg_frame_view.tyres");
RG_STATIC_ASSERT(offsetof(rg_frame_view, dashboard) == 2864, "rg_frame_view.dashboard");
RG_STATIC_ASSERT(offsetof(rg_frame_view, stage) == 2988, "rg_frame_view.stage");
RG_STATIC_ASSERT(offsetof(rg_frame_view, damage) == 3032, "rg_frame_view.damage");
RG_STATIC_ASSERT(offsetof(rg_frame_view, wipers) == 3132, "rg_frame_view.wipers");
RG_STATIC_ASSERT(offsetof(rg_frame_view, camera) == 3184, "rg_frame_view.camera");
RG_STATIC_ASSERT(offsetof(rg_frame_view, weather) == 3256, "rg_frame_view.weather");
RG_STATIC_ASSERT(offsetof(rg_frame_view, replay) == 3384, "rg_frame_view.replay");
RG_STATIC_ASSERT(offsetof(rg_frame_view, inputs) == 3416, "rg_frame_view.inputs");
RG_STATIC_ASSERT(offsetof(rg_frame_view, ground) == 3444, "rg_frame_view.ground");
RG_STATIC_ASSERT(offsetof(rg_frame_view, health) == 3456, "rg_frame_view.health");
RG_STATIC_ASSERT(offsetof(rg_frame_view, opponents) == 3468, "rg_frame_view.opponents");
RG_STATIC_ASSERT(offsetof(rg_frame_view, opponent_count) == 5824, "rg_frame_view.opponent_count");
RG_STATIC_ASSERT(offsetof(rg_frame_view, spray_cars) == 5828, "rg_frame_view.spray_cars");
RG_STATIC_ASSERT(offsetof(rg_frame_view, spray_puffs) == 7236, "rg_frame_view.spray_puffs");
RG_STATIC_ASSERT(offsetof(rg_frame_view, spray_puff_count) == 19524, "rg_frame_view.spray_puff_count");
RG_STATIC_ASSERT(offsetof(rg_frame_view, windscreen_spray_kg_per_m2_per_s) == 19528, "rg_frame_view.windscreen_spray_kg_per_m2_per_s");
RG_STATIC_ASSERT(offsetof(rg_frame_view, pause_state) == 19532, "rg_frame_view.pause_state");
RG_STATIC_ASSERT(offsetof(rg_frame_view, resume_countdown) == 19536, "rg_frame_view.resume_countdown");
RG_STATIC_ASSERT(offsetof(rg_frame_view, transmission) == 19540, "rg_frame_view.transmission");
RG_STATIC_ASSERT(offsetof(rg_frame_view, ffb) == 19544, "rg_frame_view.ffb");
RG_STATIC_ASSERT(offsetof(rg_frame_view, steering_lock_rad) == 19644, "rg_frame_view.steering_lock_rad");
RG_STATIC_ASSERT(offsetof(rg_frame_view, gear_diagnostic) == 19648, "rg_frame_view.gear_diagnostic");
RG_STATIC_ASSERT(offsetof(rg_frame_view, surface) == 19776, "rg_frame_view.surface");
RG_STATIC_ASSERT(offsetof(rg_frame_view, hud) == 19904, "rg_frame_view.hud");
RG_STATIC_ASSERT(offsetof(rg_frame_view, dash_screen) == 20492, "rg_frame_view.dash_screen");
RG_STATIC_ASSERT(offsetof(rg_frame_view, weather_fx) == 33196, "rg_frame_view.weather_fx");
RG_STATIC_ASSERT(offsetof(rg_frame_view, effects) == 33240, "rg_frame_view.effects");
RG_STATIC_ASSERT(offsetof(rg_frame_view, driver) == 33876, "rg_frame_view.driver");
RG_STATIC_ASSERT(offsetof(rg_frame_view, view) == 33908, "rg_frame_view.view");
RG_STATIC_ASSERT(offsetof(rg_frame_view, keychain) == 33960, "rg_frame_view.keychain");
RG_STATIC_ASSERT(offsetof(rg_frame_view, opponent_extras) == 34028, "rg_frame_view.opponent_extras");
RG_STATIC_ASSERT(offsetof(rg_frame_view, scatter) == 36012, "rg_frame_view.scatter");
RG_STATIC_ASSERT(offsetof(rg_frame_view, window_net) == 36028, "rg_frame_view.window_net");
RG_STATIC_ASSERT(offsetof(rg_frame_view, body_anchors) == 36044, "rg_frame_view.body_anchors");
RG_STATIC_ASSERT(offsetof(rg_frame_view, wake) == 36072, "rg_frame_view.wake");
RG_STATIC_ASSERT(offsetof(rg_frame_view, telemetry_panel_visible) == 36300, "rg_frame_view.telemetry_panel_visible");
RG_STATIC_ASSERT(offsetof(rg_frame_view, bird_count) == 36304, "rg_frame_view.bird_count");
RG_STATIC_ASSERT(offsetof(rg_frame_view, sky) == 36308, "rg_frame_view.sky");
RG_STATIC_ASSERT(offsetof(rg_frame_view, lamps) == 36416, "rg_frame_view.lamps");
RG_STATIC_ASSERT(offsetof(rg_frame_view, season) == 36448, "rg_frame_view.season");
RG_STATIC_ASSERT(offsetof(rg_frame_view, photo) == 36584, "rg_frame_view.photo");
RG_STATIC_ASSERT(offsetof(rg_frame_view, trackside_object_count) == 36616, "rg_frame_view.trackside_object_count");
RG_STATIC_ASSERT(offsetof(rg_frame_view, powertrain) == 36620, "rg_frame_view.powertrain");
RG_STATIC_ASSERT(offsetof(rg_frame_view, render_schedule) == 36644, "rg_frame_view.render_schedule");
RG_STATIC_ASSERT(offsetof(rg_frame_view, race) == 36652, "rg_frame_view.race");
RG_STATIC_ASSERT(offsetof(rg_frame_view, ghost) == 37176, "rg_frame_view.ghost");
RG_STATIC_ASSERT(offsetof(rg_frame_view, ghost_visible) == 37252, "rg_frame_view.ghost_visible");
RG_STATIC_ASSERT(sizeof(rg_host_event) == 76, "rg_host_event");
RG_STATIC_ASSERT(offsetof(rg_host_event, kind) == 0, "rg_host_event.kind");
RG_STATIC_ASSERT(offsetof(rg_host_event, action) == 4, "rg_host_event.action");
RG_STATIC_ASSERT(offsetof(rg_host_event, value) == 8, "rg_host_event.value");
RG_STATIC_ASSERT(offsetof(rg_host_event, text) == 12, "rg_host_event.text");
RG_STATIC_ASSERT(sizeof(rg_bird) == 48, "rg_bird");
RG_STATIC_ASSERT(offsetof(rg_bird, position) == 0, "rg_bird.position");
RG_STATIC_ASSERT(offsetof(rg_bird, orientation) == 12, "rg_bird.orientation");
RG_STATIC_ASSERT(offsetof(rg_bird, scale) == 28, "rg_bird.scale");
RG_STATIC_ASSERT(offsetof(rg_bird, flap_phase01) == 32, "rg_bird.flap_phase01");
RG_STATIC_ASSERT(offsetof(rg_bird, flap_amplitude01) == 36, "rg_bird.flap_amplitude01");
RG_STATIC_ASSERT(offsetof(rg_bird, head01) == 40, "rg_bird.head01");
RG_STATIC_ASSERT(offsetof(rg_bird, species) == 44, "rg_bird.species");
RG_STATIC_ASSERT(offsetof(rg_bird, mesh) == 45, "rg_bird.mesh");
RG_STATIC_ASSERT(offsetof(rg_bird, lod) == 46, "rg_bird.lod");
RG_STATIC_ASSERT(offsetof(rg_bird, reserved) == 47, "rg_bird.reserved");
