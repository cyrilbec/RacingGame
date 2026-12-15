// Partagé par le sol d'herbe (GrassGround.gdshader) et les brins (GrassBlades.gdshader) : même texture, mêmes variations
// à grande échelle et même champ de dégâts, pour que les brins aient exactement la teinte du sol qui les porte.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool use_texture = true;
uniform vec2 uv_scale = vec2(1.0);
uniform vec2 uv_offset = vec2(0.0);
uniform vec3 tint : source_color = vec3(1.0);
uniform mat3 color_tone = mat3(1.0);                                // matrice de couleur vegetation.grass (contrat), identité par défaut
uniform vec3 plain_color : source_color = vec3(0.33, 0.40, 0.18);   // sans texture
uniform vec3 soil_color : source_color = vec3(0.29, 0.23, 0.16);    // terre à nu
global uniform sampler2D rg_grass_damage : filter_linear, repeat_disable;
global uniform vec4 rg_grass_damage_window;       // origine X, origine Z, taille (m), texel (m)
global uniform float rg_offroad_wetness;
global uniform float rg_ground_tint;              // amplitude des plages de teinte du sol vues d'avion (grass.tint de materials_look.json) ; 0 : aucune
#include "res://Track/WetGround.gdshaderinc"
#include "res://Track/GrassSeason.gdshaderinc"

float grass_hash(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float grass_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(grass_hash(i), grass_hash(i + vec2(1.0, 0.0)), f.x),
		mix(grass_hash(i + vec2(0.0, 1.0)), grass_hash(i + vec2(1.0)), f.x), f.y);
}

float grass_fbm(vec2 p) {
	float s = 0.0;
	float a = 0.5;
	mat2 r = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
	for (int i = 0; i < 4; i++) {
		s += a * grass_noise(p);
		p = r * p * 2.03 + 17.1;
		a *= 0.5;
	}
	return s / 0.9375;
}

// Texture d'origine aux UV du maillage ; une seconde lecture tournée, dosée par un bruit large, casse la répétition.
vec2 grass_turned(vec2 st) {
	return vec2(st.x * 0.8 - st.y * 0.6, st.x * 0.6 + st.y * 0.8) * 0.73 + vec2(0.31, 0.57);
}

float grass_turn_weight(vec2 world) {
	return smoothstep(0.3, 0.7, grass_noise(world * 0.17 + 9.0)) * 0.6;
}

vec3 grass_base(vec2 uv, vec2 world) {
	if (!use_texture) return plain_color * tint;
	vec2 st = uv * uv_scale + uv_offset;
	return mix(texture(albedo_tex, st).rgb, texture(albedo_tex, grass_turned(st)).rgb, grass_turn_weight(world)) * tint;
}

// Même lecture à un niveau de mipmap imposé : teinte moyenne du sol sous une touffe (vertex shader des brins).
vec3 grass_base_lod(vec2 uv, vec2 world, float lod) {
	if (!use_texture) return plain_color * tint;
	vec2 st = uv * uv_scale + uv_offset;
	return mix(textureLod(albedo_tex, st, lod).rgb, textureLod(albedo_tex, grass_turned(st), lod).rgb, grass_turn_weight(world)) * tint;
}

// Variation de l'herbe (plan 86, GrassVariation) : bruit de valeur lissé, haché par fract(sin(dot(i, (127.1, 311.7))) x 43758.5453) ; même formule côté Unreal (rg_grass.py).
float gv_hash(vec2 i) {
	return fract(sin(dot(i, vec2(127.1, 311.7))) * 43758.5453);
}

float gv_noise(vec2 q) {
	vec2 i = floor(q);
	vec2 f = fract(q);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(gv_hash(i), gv_hash(i + vec2(1.0, 0.0)), f.x), mix(gv_hash(i + vec2(0.0, 1.0)), gv_hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Zones sèches ou vertes (dizaines de mètres, puis mètres) et touffes (décimètres).
vec3 grass_variation(vec3 base, vec2 world) {
	float wide = grass_fbm(world * 0.045);
	float patches = grass_fbm(world * 0.37 + 31.0);
	float dry = smoothstep(0.52, 0.74, wide * 0.7 + patches * 0.3);
	float lush = smoothstep(0.52, 0.74, (1.0 - wide) * 0.7 + (1.0 - patches) * 0.3);
	float luma = dot(base, vec3(0.299, 0.587, 0.114));
	vec3 col = mix(base, vec3(1.45, 1.12, 0.55) * luma, dry * 0.55);
	col = mix(col, base * vec3(0.78, 1.04, 0.72), lush * 0.6);
	float tufts = grass_noise(world * 3.1 + 5.0) * 0.6 + grass_noise(world * 8.7) * 0.4;
	col *= 0.83 + 0.34 * tufts;
	if (rg_ground_tint > 0.0) {
		// Plages de centaines de mètres : plus sèches et claires, ou plus vertes et sombres (lisibles surtout vues d'avion).
		float k = (grass_fbm(world * 0.0042 + 71.0) * 0.65 + grass_fbm(world * 0.013 + 13.0) * 0.35 - 0.5) * 2.0;
		col *= 1.0 + rg_ground_tint * k * vec3(0.55, 0.3, -0.2);
	}
	return col;
}

// r : herbe couchée, g : terre à nu, ba : sens du passage (monde XZ). Neutre hors de la fenêtre.
vec4 grass_damage(vec2 world) {
	if (rg_grass_damage_window.z <= 0.0) return vec4(0.0);
	vec2 uv = (world - rg_grass_damage_window.xy) / rg_grass_damage_window.z;
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return vec4(0.0);
	vec4 s = textureLod(rg_grass_damage, uv, 0.0);
	return vec4(s.r, s.g, s.ba * (255.0 / 127.0) - vec2(128.0 / 127.0));
}

// Terre à nu : par plaques puis continue à mesure que l'herbe s'arrache, bords déchiquetés ; nul sur un champ intact.
float grass_bare(float torn, vec2 world) {
	float ragged = grass_noise(world * 6.5) * 0.45 + grass_noise(world * 23.0) * 0.35 + grass_noise(world * 71.0) * 0.2;
	return smoothstep(0.0, 0.45, torn * 1.5 - 0.03 - ragged * 0.65);
}
