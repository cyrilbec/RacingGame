shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Sol meuble (sable, gravier) des circuits importés : relief procédural en parallax occlusion mapping
// (bosses, ondulations, grains, paillettes), ornières lues dans le champ global rg_soil_ruts (GroundFieldTextures).
// Projection en coordonnées monde (XZ) : les bacs sont quasi plats, le maillage AC n'a ni tangentes ni densité
// suffisante pour un déplacement réel. Mode texture : la texture d'origine du circuit garde sa teinte.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool use_texture = false;
uniform float texture_tile = 0.5;                 // répétitions par mètre
uniform vec3 tint : source_color = vec3(1.0);
uniform vec3 sand_light : source_color = vec3(0.84, 0.73, 0.54);
uniform vec3 sand_dark : source_color = vec3(0.63, 0.51, 0.35);
uniform vec3 sand_wet : source_color = vec3(0.47, 0.37, 0.25);
uniform float relief = 0.03;                      // m, amplitude des bosses
uniform float ripple_amp = 0.005;                 // m, ondulations (sable seulement)
uniform float pebble_amp = 0.0;                   // m, cailloux (gravier)
uniform int pom_steps = 24;
uniform float pom_fade_distance = 20.0;
global uniform sampler2D rg_soil_ruts : filter_linear, repeat_disable;
global uniform vec4 rg_soil_ruts_window;          // origine X, origine Z, taille (m), texel (m)
global uniform float rg_offroad_wetness;
#include "res://Track/WetGround.gdshaderinc"

const float RUT_ZERO = 191.0 / 255.0;             // octet 191 : hauteur nulle (voir SoilRutGrid de l'hôte)
const float RUT_RANGE = 0.2;                      // m couverts par 0..1 : -0,15 à +0,05

varying vec3 wpos;
varying vec3 wnormal;

float hash(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

vec2 hash22(vec2 p) {
	vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.xx + q.yz) * q.zy);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x),
		mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), f.x), f.y);
}

float fbm(vec2 p) {
	float s = 0.0;
	float a = 0.5;
	mat2 r = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
	for (int i = 0; i < 4; i++) {
		s += a * vnoise(p);
		p = r * p * 2.03 + 17.1;
		a *= 0.5;
	}
	return s / 0.9375;
}

float rut_at(vec2 p) {
	if (rg_soil_ruts_window.z <= 0.0) return 0.0;
	vec2 uv = (p - rg_soil_ruts_window.xy) / rg_soil_ruts_window.z;
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return 0.0;
	return (textureLod(rg_soil_ruts, uv, 0.0).r - RUT_ZERO) * RUT_RANGE;
}

// warp et mask varient lentement : calculés une fois par fragment, hors de la boucle de parallax.
float soil_height(vec2 p, float warp, float mask) {
	float lumps = (fbm(p * 1.1) - 0.5) * relief;
	float clumps = (vnoise(p * 7.0) - 0.5) * relief * 0.4;
	float phase = dot(p, vec2(0.6, 0.8)) * 45.0 + warp;
	float rip = 0.5 + 0.5 * sin(phase + 0.7 * sin(phase));
	float pebbles = (vnoise(p * 38.0) - 0.5) * pebble_amp;
	return lumps + clumps + (rip - 0.5) * ripple_amp * mask + pebbles;
}

float total_height(vec2 p, float warp, float mask) {
	return soil_height(p, warp, mask) + rut_at(p);
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 V = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);
	float dist = length(CAMERA_POSITION_WORLD - wpos);
	vec2 base = wpos.xz;
	float warp = fbm(base * 0.3) * 12.0;
	float mask = smoothstep(0.35, 0.75, vnoise(base * 0.22 + 3.0));

	// Parallax occlusion : le rayon de vue traverse la couche relief + ornières.
	vec2 p = base;
	float pom = 1.0 - smoothstep(pom_fade_distance * 0.6, pom_fade_distance, dist);
	if (pom > 0.0) {
		vec2 slope = V.xz / max(V.y, 0.12) * pom;
		float top = relief * 0.75 + 0.03;
		float bottom = -relief * 0.75 - 0.15;
		vec2 q_prev = base + slope * top;
		float d_prev = total_height(q_prev, warp, mask) - top;
		p = base + slope * bottom;
		for (int i = 1; i <= pom_steps; i++) {
			float H = mix(top, bottom, float(i) / float(pom_steps));
			vec2 q = base + slope * H;
			float d = total_height(q, warp, mask) - H;
			if (d >= 0.0) {
				float k = d_prev / min(d_prev - d, -1e-5);
				p = mix(q_prev, q, clamp(k, 0.0, 1.0));
				break;
			}
			q_prev = q;
			d_prev = d;
		}
	}

	float fw = length(fwidth(base));
	float e = max(0.004, fw);
	float hx = soil_height(p + vec2(e, 0.0), warp, mask) - soil_height(p - vec2(e, 0.0), warp, mask);
	float hz = soil_height(p + vec2(0.0, e), warp, mask) - soil_height(p - vec2(0.0, e), warp, mask);
	float er = max(rg_soil_ruts_window.w, 0.01);
	float rx = rut_at(p + vec2(er, 0.0)) - rut_at(p - vec2(er, 0.0));
	float rz = rut_at(p + vec2(0.0, er)) - rut_at(p - vec2(0.0, er));
	vec3 n = wnormal + vec3(-(hx / (2.0 * e) + rx / (2.0 * er)), 0.0, -(hz / (2.0 * e) + rz / (2.0 * er)));

	// Grains : micro-relief et paillettes, effacés quand le pixel couvre plusieurs grains.
	float grain_vis = 1.0 - smoothstep(0.002, 0.009, fw);
	vec2 gn = vec2(vnoise(p * 260.0), vnoise(p * 260.0 + 51.7)) - 0.5;
	n.xz += gn * 0.9 * grain_vis;
	vec2 cell = p * 170.0;
	vec2 cid = floor(cell);
	float glint = step(0.985, hash(cid + 7.3)) * (1.0 - smoothstep(0.25, 0.4, length(fract(cell) - 0.5)))
		* (1.0 - smoothstep(0.003, 0.014, fw));
	n.xz += (hash22(cid) - 0.5) * 1.4 * glint;
	n = normalize(n);

	float broad = fbm(p * 0.35);
	vec3 col;
	if (use_texture) {
		col = texture(albedo_tex, p * texture_tile).rgb * tint * (0.9 + 0.2 * broad);
	} else {
		float mid = vnoise(p * 3.0);
		col = mix(sand_dark, sand_light, clamp(0.3 + 0.65 * broad + 0.2 * (mid - 0.5), 0.0, 1.0));
		float speck = hash(floor(p * 220.0));
		float speck_vis = 1.0 - smoothstep(0.003, 0.012, fw);
		col *= mix(1.0, 0.8 + 0.4 * speck, 0.6 * speck_vis);
		col *= mix(1.0, 0.5, step(0.95, speck) * speck_vis);
	}
	float h0 = soil_height(p, warp, mask);
	col *= 0.84 + 0.16 * clamp(h0 / max(relief, 1e-3) * 1.2 + 0.5, 0.0, 1.0);
	// Sol remué (ornières) : plus sombre, plus humide en dessous.
	float disturbed = clamp(-rut_at(p) * 25.0, 0.0, 1.0);
	col = mix(col, col * mix(vec3(1.0), sand_wet / sand_light, 0.6), disturbed);

	float wet = rg_offroad_wetness;
	ALBEDO = wet_ground(col, wet);
	ROUGHNESS = mix(mix(0.96, 0.86, disturbed), 0.2, glint) * (1.0 - 0.4 * wet);
	SPECULAR = mix(0.3, 0.9, glint) + 0.12 * wet;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
