shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Reproduit ksMultilayer_* d'Assetto Corsa : un masque RGBA (UV du maillage) dose quatre textures
// de détail répétées. La base (txDiffuse) est conservée pour les routes (mode "modulate") ou
// remplacée par le détail pour les sols teintés par le shader (herbe, terre : mode "replace").
// Ajouts par rapport à AC : brouillage de la répétition, relief de détail sans tangentes.

uniform sampler2D base_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mask_tex : filter_linear_mipmap, repeat_enable;
uniform sampler2D layer_r : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D layer_g : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D layer_b : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D layer_a : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

#include "res://Track/RoadState.gdshaderinc"
#include "res://Track/AsphaltDetail.gdshaderinc"
#include "res://Track/KerbDetail.gdshaderinc"

uniform bool use_base = false;
uniform bool replace_base = true;       // true : le détail remplace la base (sols teintés)
uniform bool use_normal = false;
uniform vec4 layer_enabled = vec4(1.0, 0.0, 0.0, 0.0);   // 0 : couche absente
uniform vec4 layer_tile = vec4(1.0);                      // répétitions de chaque couche par UV
uniform float detail_mean = 0.5;                           // luminance moyenne des couches actives
uniform float detail_strength : hint_range(0.0, 2.0) = 0.8; // grain des routes (magicMult)
uniform float normal_tile = 8.0;
uniform float normal_strength : hint_range(0.0, 2.0) = 0.6;
uniform bool normal_flip_green = false;
uniform float roughness_base : hint_range(0.0, 1.0) = 0.9;
uniform float fresnel_c : hint_range(0.0, 1.0) = 0.0;
uniform float fresnel_exp : hint_range(0.5, 16.0) = 6.0;
uniform float specular_level : hint_range(0.0, 1.0) = 0.3;
uniform float anti_tiling : hint_range(0.0, 1.0) = 1.0;
global uniform float rg_offroad_wetness;
#include "res://Track/GrassSeason.gdshaderinc"
uniform mat3 grass_tone = mat3(1.0);    // matrice de couleur vegetation.grass (contrat) du sol d'herbe, identité par défaut
uniform mat3 color_tone = mat3(1.0);    // matrice de couleur du calque RoadTone (contrat) des surfaces en dur, identité par défaut
uniform bool grass_surface = false;     // sol d'herbe des textures AC (classe herbe) : teinte jaunie selon la saison
#include "res://Track/WetGround.gdshaderinc"
uniform bool road_state = false;        // route ou vibreur cuit (UV2) : applique l'état de route
uniform float road_kind = 0.0;          // 0 route, 1 vibreur
uniform vec2 slab_cells = vec2(0.0);    // dalles par tuile UV (béton) ; 0 : teinte par dalle inactive
uniform float slab_tint : hint_range(0.0, 0.3) = 0.0;
uniform bool grass_ground = false;      // herbe du circuit à bord de piste (grass.style 2) : variations sèches/vertes, bande de terre
#include "res://Track/Verge.gdshaderinc"

float hash(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x),
		mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), f.x), f.y);
}

// Deux lectures à échelles/angles différents, mélangées par un bruit large : la répétition
// visible des textures de détail (damier d'herbe) disparaît.
vec3 detail_sample(sampler2D tex, vec2 uv) {
	vec3 a = texture(tex, uv).rgb;
	if (anti_tiling <= 0.0) return a;
	vec2 rotated = vec2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.37 + vec2(0.31, 0.57);
	vec3 b = texture(tex, rotated).rgb;
	float k = smoothstep(0.3, 0.7, value_noise(uv * 0.11));
	return mix(a, b, k * 0.5 * anti_tiling);
}

void fragment() {
	vec4 mask = texture(mask_tex, UV);
	vec4 weight = mask * layer_enabled;
	float total = weight.x + weight.y + weight.z + weight.w;
	// Là où le masque ne dose rien, la première couche active prend le relais.
	vec4 first = vec4(0.0);
	if (layer_enabled.x > 0.5) first.x = 1.0;
	else if (layer_enabled.y > 0.5) first.y = 1.0;
	else if (layer_enabled.z > 0.5) first.z = 1.0;
	else first.w = 1.0;
	float gap = clamp(1.0 - total, 0.0, 1.0);
	weight += first * gap;
	weight /= max(weight.x + weight.y + weight.z + weight.w, 1e-4);

	// Route ou vibreur cuit : le grain AC (detail_sample) est remplacé par asphalt_detail.
	bool road_on = road_state && road_valid(UV2);
	bool asphalt_replaces = road_on && use_base && !replace_base;
	vec3 detail = vec3(0.0);
	if (!asphalt_replaces) {
		if (weight.x > 0.001) detail += weight.x * detail_sample(layer_r, UV * layer_tile.x);
		if (weight.y > 0.001) detail += weight.y * detail_sample(layer_g, UV * layer_tile.y);
		if (weight.z > 0.001) detail += weight.z * detail_sample(layer_b, UV * layer_tile.z);
		if (weight.w > 0.001) detail += weight.w * detail_sample(layer_a, UV * layer_tile.w);
	}

	vec3 albedo = detail;
	if (use_base) {
		vec3 base = texture(base_tex, UV).rgb;
		if (replace_base) {
			albedo = detail;
		} else if (asphalt_replaces) {
			albedo = base;
		} else {
			float grain = dot(detail, vec3(0.299, 0.587, 0.114)) / max(detail_mean, 0.02);
			albedo = base * mix(1.0, clamp(grain, 0.5, 1.6), detail_strength);
		}
	}
	// Béton : chaque dalle (cellule de la grille de joints de la texture) a sa luminosité et une dominante légèrement chaude ou froide.
	if (slab_tint > 0.0 && slab_cells.x > 0.5 && use_base && !replace_base) {
		vec2 cell = floor(UV * slab_cells);
		float h1 = hash(cell + vec2(3.1, 7.7));
		float h2 = hash(cell + vec2(19.3, 1.9));
		albedo *= (1.0 + slab_tint * (h1 - 0.5) * 2.0) * vec3(1.0 + 0.35 * slab_tint * (h2 - 0.5), 1.0, 1.0 - 0.5 * slab_tint * (h2 - 0.5));
	}
	albedo = max(color_tone * albedo, vec3(0.0));   // calque RoadTone : après la teinte par dalle, avant le détail d'asphalte et l'éclairage
	float verge_soil_weight = 0.0;
	if (grass_ground && replace_base && verge_on()) albedo = verge_ground(albedo, (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xz, verge_soil_weight);
	// Humidité hors piste : sols teintés (herbe, terre) ; les surfaces en dur (mode modulate) reçoivent la carte d'eau ou,
	// hors carte, le film paved_wet_film.
	bool paved = use_base && !replace_base;
	float ground_wet = paved ? 0.0 : rg_offroad_wetness;
	if (grass_surface && replace_base) albedo = max(grass_tone * grass_season(albedo), vec3(0.0));
	else if (!road_on && !paved) albedo = season_far(albedo);
	ALBEDO = wet_ground(albedo, ground_wet);

	float ndv = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float sheen = fresnel_c * pow(1.0 - ndv, fresnel_exp);
	ROUGHNESS = clamp(roughness_base - sheen, 0.12, 1.0) * (1.0 - 0.4 * ground_wet);
	SPECULAR = min(1.0, specular_level + 0.12 * ground_wet);

	if (use_normal && !asphalt_replaces) {
		// Repère tangent déduit des dérivées d'écran : le GLB n'a pas de tangentes.
		vec2 uv = UV * normal_tile;
		vec3 sampled = texture(detail_normal, uv).xyz * 2.0 - 1.0;
		if (normal_flip_green) sampled.y = -sampled.y;
		sampled.xy *= normal_strength;
		vec3 dp1 = dFdx(VERTEX);
		vec3 dp2 = dFdy(VERTEX);
		vec2 duv1 = dFdx(uv);
		vec2 duv2 = dFdy(uv);
		vec3 n = normalize(NORMAL);
		vec3 dp2perp = cross(dp2, n);
		vec3 dp1perp = cross(n, dp1);
		vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
		vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
		float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
		mat3 tbn = mat3(t * scale, b * scale, n);
		NORMAL = normalize(tbn * normalize(sampled));
	}

	if (road_on) {
		vec2 so = vec2(mod(UV2.x, rg_road_grid.w), UV2.y);
		vec3 road_albedo = ALBEDO;
		float road_roughness = ROUGHNESS;
		float road_specular = SPECULAR;
		vec3 road_normal = NORMAL;
		if (!road_debug_apply(so, road_kind, road_albedo, road_roughness, road_specular)) {
			vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
			if (asphalt_replaces) {
				vec3 detail_ts = vec3(0.0, 0.0, 1.0);
				asphalt_detail(world_pos, albedo, road_albedo, road_roughness, detail_ts, road_kind);
				road_normal = asphalt_perturb(road_normal, VERTEX, world_pos.xz, detail_ts);
			}
			if (road_kind > 0.5) kerb_detail(so, VERTEX, road_albedo, road_roughness, road_normal);
			road_state_apply_kind(so, world_pos, TIME, road_albedo, road_roughness, road_specular, road_normal, VIEW_MATRIX, road_kind);
			if (paved) paved_wet_film(rg_offroad_wetness * road_water_uncovered(so), road_albedo, road_roughness);
		}
		ALBEDO = road_albedo;
		ROUGHNESS = road_roughness;
		SPECULAR = road_specular;
		NORMAL = road_normal;
	} else if (paved) {
		vec3 paved_albedo = ALBEDO;
		float paved_roughness = ROUGHNESS;
		paved_wet_film(rg_offroad_wetness, paved_albedo, paved_roughness);
		ALBEDO = paved_albedo;
		ROUGHNESS = paved_roughness;
	}
}
