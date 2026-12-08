shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "res://Track/RoadState.gdshaderinc"

// Bandes de pied de mur (wallfoot.json, plan 94, contrat-aspect) : sol sali au pied du mur (wallfoot) et voile/éclaboussures sur le mur (wallbase).
// UV : x = travers (voir contrat-format), y = abscisse ; CUSTOM0 = (longueur m, largeur m, graine, teinte). Les ombres reçues restent actives.

uniform int wall_kind = 0;                 // 0 wallfoot, 1 wallbase
uniform vec2 fade_range = vec2(120.0, 150.0);
global uniform float rg_offroad_wetness;

varying vec4 v_info;
varying float v_opacity;
varying vec2 v_axis;

float rb_hash(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float rb_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(rb_hash(i), rb_hash(i + vec2(1.0, 0.0)), f.x), mix(rb_hash(i + vec2(0.0, 1.0)), rb_hash(i + vec2(1.0)), f.x), f.y);
}

void vertex() {
	v_info = CUSTOM0;
	v_axis = abs(TANGENT.x) > abs(TANGENT.z) ? vec2(1.0, 0.0) : vec2(0.0, 1.0);
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 to_eye = CAMERA_POSITION_WORLD - world;
	float d = length(to_eye);
	VERTEX += to_eye / max(d, 1e-3) * (0.0004 * d);
	v_opacity = COLOR.r;
}

void fragment() {
	float tone = v_info.w;
	float width_m = max(v_info.y, 1e-3);
	float u = UV.x;
	vec3 world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 albedo;
	float roughness;
	float specular = 0.5;
	float alpha;
	if (wall_kind == 0) {
		vec2 p = world.xz;
		float grain = 0.6 * rb_noise(p * 90.0) + 0.4 * rb_noise(p * 240.0);
		float patch = 0.6 * rb_noise(p * 1.3) + 0.4 * rb_noise(p * 4.5);
		float edge = 0.35 + 0.65 * patch;
		float carpet = 1.0 - smoothstep(0.35 * edge, edge, u);
		float line = 1.0 - smoothstep(0.0, 0.04 / width_m, u);
		albedo = mix(vec3(0.045, 0.043, 0.040), vec3(0.170, 0.125, 0.075), tone) * (0.7 + 0.6 * grain);
		albedo = mix(albedo, albedo * 0.35, line);
		alpha = max(0.85 * line, 0.75 * carpet * (0.55 + 0.45 * grain)) * v_opacity;
		roughness = 0.92;
		specular = 0.25;
	} else {
		vec2 q = vec2(dot(world.xz, v_axis), world.y);
		float top = 0.25 + 0.75 * (0.7 * rb_noise(q * vec2(1.7, 0.0)) + 0.3 * rb_noise(q * vec2(9.0, 0.0)));
		float veil = 1.0 - smoothstep(0.15 * top, top, u);
		float splash = step(0.78, rb_noise(q * vec2(38.0, 45.0))) * (1.0 - u);
		albedo = mix(vec3(0.050, 0.047, 0.043), vec3(0.150, 0.112, 0.070), tone);
		if (u < 0.12) albedo *= 0.5;
		alpha = clamp(0.70 * veil + 0.35 * splash, 0.0, 1.0) * v_opacity;
		roughness = 0.9;
	}
	alpha *= 1.0 - smoothstep(fade_range.x, fade_range.y, length(VERTEX));
	paved_wet_film(rg_offroad_wetness, albedo, roughness);
	ALBEDO = albedo;
	ALPHA = alpha;
	ROUGHNESS = roughness;
	SPECULAR = specular;
}
