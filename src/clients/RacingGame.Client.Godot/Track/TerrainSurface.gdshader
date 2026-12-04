shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform float road_half_width;
uniform float shoulder_edge;
uniform float stage_length;
uniform vec2 village;
uniform vec3 asphalt_color : source_color = vec3(0.200, 0.216, 0.239);
uniform vec3 wear_color : source_color = vec3(0.267, 0.286, 0.318);
uniform vec3 paint_color : source_color = vec3(0.89, 0.89, 0.84);
uniform vec3 shoulder_color : source_color = vec3(0.37, 0.33, 0.26);
uniform vec3 alpine_color : source_color = vec3(0.302, 0.357, 0.243);
uniform vec3 rock_color : source_color = vec3(0.306, 0.337, 0.388);
uniform vec3 curb_red : source_color = vec3(0.59, 0.15, 0.12);
global uniform float rg_offroad_wetness;
#include "res://Track/WetGround.gdshaderinc"

varying vec3 world_position;
varying vec3 world_normal;

float hash2(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise2(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), f.x),
		mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0)), f.x), f.y);
}

float stripe(float distance_to_center, float half_width, float aa) {
	float coverage = min(1.0, half_width / aa);
	return coverage * (1.0 - smoothstep(max(0.0, half_width - aa), half_width + aa, abs(distance_to_center)));
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
	float s = UV.x;
	float lateral = abs(UV.y);
	float aa = max(fwidth(UV.y) * 0.5, 0.005);
	float along_aa = max(fwidth(s) * 0.5, 0.01);
	float on_stage = smoothstep(-0.25, 0.05, s) * (1.0 - smoothstep(stage_length - 0.05, stage_length + 0.25, s));
	float road = (1.0 - smoothstep(road_half_width - 0.04, road_half_width + 0.04 + aa, lateral)) * on_stage;
	float shoulder = (1.0 - smoothstep(shoulder_edge - 0.13, shoulder_edge + 0.26, lateral)) * on_stage;

	vec2 world = world_position.xz;
	float broad = noise2(world * 0.22);
	float granular = noise2(world * 3.7);
	float fine_filter = 1.0 - smoothstep(0.015, 0.09, length(fwidth(world)));
	float fine = (noise2(world * 34.0) - 0.5) * fine_filter;
	float slope = 1.0 - normalize(world_normal).y;
	float scree = smoothstep(0.085, 0.34, slope + (broad - 0.5) * 0.13);
	float layers = noise2(vec2(world_position.x * 0.51 + world_position.z * 0.24, world_position.y * 2.0));
	vec3 mountains = mix(alpine_color * (0.87 + broad * 0.29),
		rock_color * (0.76 + broad * 0.24 + layers * 0.24), scree);
	vec3 terrain = mix(mountains, shoulder_color * (0.86 + granular * 0.27), shoulder);
	float square_radius = length(vec2((s - 1123.0) / 14.0, (UV.y - 10.7) / 7.4));
	float square = (1.0 - smoothstep(0.86, 1.02, square_radius + broad * 0.055)) *
		smoothstep(shoulder_edge, shoulder_edge + 0.7, UV.y);
	vec3 square_gravel = shoulder_color * (1.56 + granular * 0.17 + fine * 0.13);
	terrain = mix(terrain, square_gravel, square);

	float wear = 1.0 - smoothstep(0.11, 0.45, abs(lateral - 1.44 + 0.075 * (broad - 0.5)));
	vec3 bitumen = mix(asphalt_color, wear_color, wear * (0.62 + broad * 0.3));
	bitumen *= 0.94 + broad * 0.10 + (granular - 0.5) * 0.09 + fine * 0.29;
	float edges = stripe(lateral - (road_half_width - 0.15), 0.06, aa);
	float center = stripe(lateral, 0.047, aa);
	float dash = stripe(mod(s, 10.0) - 5.0, 1.45, along_aa);
	float outside_village = 1.0 - step(village.x, s) * step(s, village.y);
	float paint = max(edges, center * dash * outside_village);
	float worn_paint = (0.84 + granular * 0.13 + fine * 0.12) * paint;
	vec3 tarmac = mix(bitumen, paint_color, worn_paint);

	float curb_side = step(0.0001, UV2.x * UV.y);
	float curb = clamp(abs(UV2.x), 0.0, 1.0) * curb_side * stripe(lateral - 3.50, 0.32, aa) * on_stage;
	float curb_tile = smoothstep(0.9 - along_aa, 0.9 + along_aa, mod(s, 1.8));
	vec3 curb_color = mix(curb_red, paint_color * 0.88, curb_tile) * (0.9 + granular * 0.18);

	// Humidité hors piste (uniforme global) : la bande de roulement reçoit la surcouche d'eau de RubberOverlay.
	float ground_wet = rg_offroad_wetness * (1.0 - road);
	ALBEDO = wet_ground(mix(mix(terrain, curb_color, curb), tarmac, road), ground_wet);
	ROUGHNESS = mix(mix(0.94, 0.79, curb), mix(0.87 - wear * 0.2, 0.76, paint), road) * (1.0 - 0.4 * ground_wet);
	SPECULAR = mix(0.28, 0.39 + 0.10 * wear, road) + 0.12 * ground_wet;
}
