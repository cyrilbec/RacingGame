shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

// Sol d'herbe des circuits importés : texture d'origine aux UV du maillage (teinte conservée), zones sèches ou vertes et
// touffes, normales fibreuses légèrement anisotropes en coordonnées monde (le maillage AC n'a pas de tangentes), herbe
// couchée et terre à nu lues dans le champ global rg_grass_damage (GroundFieldTextures).

#include "res://Track/GrassCommon.gdshaderinc"
#include "res://Track/Verge.gdshaderinc"

uniform float fibre_relief = 0.0045;              // m
uniform float tuft_relief = 0.018;                // m
uniform float max_luma = 0.0;                     // clé grass.maxLuma : plafond doux de luminance du sol (0 : aucun)
uniform float backlight_specular = 0.0;           // clé grass.backlight : reflet éteint aux angles rasants, contre-jour compris (0 : aucun)

varying vec3 wpos;
varying vec3 wnormal;

// Bruit de valeur et ses dérivées : (valeur, d/dx, d/dy).
vec3 grass_noised(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	vec2 du = 6.0 * f * (1.0 - f);
	float a = grass_hash(i);
	float b = grass_hash(i + vec2(1.0, 0.0));
	float c = grass_hash(i + vec2(0.0, 1.0));
	float d = grass_hash(i + vec2(1.0));
	float k = a - b - c + d;
	return vec3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y,
		du * (vec2(b - a, c - a) + k * u.yx));
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 world = wpos.xz;
	float fw = length(fwidth(world));
	vec4 damage = grass_damage(world);
	float bare = grass_bare(damage.y, world);
	float crush = damage.x * (1.0 - bare);
	vec2 dir = damage.zw;
	vec3 col = grass_variation(grass_base(UV, world), world);
	float verge_soil_weight = 0.0;
	if (verge_on()) col = verge_ground(grass_base(UV, world), world, verge_soil_weight);

	// Fibres : trois familles de bruit étiré à angles fixes, dosées par un bruit large (aucune rotation dépendant de la
	// position, qui déformerait le motif loin de l'origine). L'herbe couchée privilégie la famille la plus proche du passage.
	vec2 grad = vec2(0.0);
	float fibres = 0.5;
	float vis = 1.0 - smoothstep(0.004, 0.018, fw);
	if (vis > 0.0) {
		vec2 warped = world + (vec2(grass_noise(world * 7.0), grass_noise(world * 7.0 + 19.3)) - 0.5) * 0.06;
		float total = 0.0;
		float height = 0.0;
		vec2 slope = vec2(0.0);
		for (int k = 0; k < 3; k++) {
			float angle = 0.35 + float(k) * 1.0471976;
			vec2 axis = vec2(cos(angle), sin(angle));
			vec2 across = vec2(-axis.y, axis.x);
			float free_weight = pow(grass_noise(world * 1.7 + 13.0 * float(k)), 4.0) + 0.02;
			float laid_weight = pow(abs(dot(axis, dir)), 12.0) + 0.01;
			float weight = mix(free_weight, laid_weight, crush);
			vec3 n = grass_noised(vec2(dot(warped, axis), dot(warped, across)) * vec2(22.0, 150.0) + 41.0 * float(k));
			height += weight * n.x;
			slope += weight * (n.y * 22.0 * axis + n.z * 150.0 * across);
			total += weight;
		}
		fibres = mix(0.5, height / total, vis);
		grad = slope / total * fibre_relief * mix(1.0, 0.45, crush) * vis;
	}
	vec3 tuft = grass_noised(world * 9.0);
	grad += tuft.yz * 9.0 * tuft_relief * (1.0 - smoothstep(0.02, 0.1, fw)) * (1.0 - 0.6 * crush);

	col *= 0.8 + 0.4 * fibres;
	// Herbe couchée : plus claire quand on regarde dans le sens du passage, plus sombre à contresens.
	vec3 view = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);
	vec2 toward = view.xz / max(length(view.xz), 1e-4);
	col = mix(col, col * vec3(1.08, 1.0, 0.72), crush);
	col *= 1.0 - crush * (0.24 + 0.2 * dot(toward, dir));

	// Terre à nu : brune, granuleuse, quelques restes de racines vertes.
	if (bare > 0.0) {
		float grain = grass_noise(world * 35.0);
		vec3 soil = soil_color * (0.65 + 0.7 * grain) * (0.82 + 0.36 * grass_noise(world * 110.0));
		soil = mix(soil, col * 0.7, smoothstep(0.78, 0.9, grass_noise(world * 52.0 + 7.0)) * 0.7);
		soil *= 1.0 - 0.3 * rg_offroad_wetness;
		vec3 clod = grass_noised(world * 45.0);
		vec2 soil_grad = clod.yz * 45.0 * 0.007 * (1.0 - smoothstep(0.006, 0.03, fw));
		col = mix(col, soil, bare * 0.92);
		grad = mix(grad, soil_grad, bare);
	}

	if (verge_soil_weight > 0.0) grad = mix(grad, grass_noised(world * 45.0).yz * 45.0 * 0.007 * (1.0 - smoothstep(0.006, 0.03, fw)), verge_soil_weight);
	if (max_luma > 0.0) {
		// Les zones sèches (x1,45 de luminance) et la bande de bord de piste (x1,4) dépassent la texture : plafond doux.
		float lum = dot(col, vec3(0.299, 0.587, 0.114));
		col *= mix(1.0, max_luma / max(lum, 1e-3), smoothstep(max_luma * 0.85, max_luma * 1.3, lum));
	}
	float wet = rg_offroad_wetness;
	ALBEDO = wet_ground(max(color_tone * grass_season(col), vec3(0.0)), wet);
	ROUGHNESS = mix(mix(0.93, 0.55, wet), mix(0.95, 0.18, wet), max(bare, verge_soil_weight));
	SPECULAR = 0.2 + 0.25 * wet;
	vec3 n = normalize(wnormal + vec3(-grad.x, 0.0, -grad.y));
	if (backlight_specular > 0.0) {
		// Fresnel rasant sur herbe rugueuse : voile blanc à contre-jour ; reflet et brillance retirés quand on s'approche du rasant.
		float graze = pow(1.0 - clamp(dot(n, view), 0.0, 1.0), 2.0) * backlight_specular;
		SPECULAR *= 1.0 - graze;
		ROUGHNESS = mix(ROUGHNESS, 1.0, graze);
	}
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
