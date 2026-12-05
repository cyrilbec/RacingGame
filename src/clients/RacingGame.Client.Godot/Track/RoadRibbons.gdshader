shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx, shadows_disabled;

#include "res://Track/RoadState.gdshaderinc"

// Rubans d'habillage de la chaussée (ribbons.json) : joints de dalles en creux avec mastic et arêtes écaillées, réparations d'enrobé,
// taches d'huile, traces, plaques d'égout et grilles, peinture usée. Dérivé de RoadDecal.gdshader : l'eau et le film d'humidité suivent la route sous le ruban (TEXCOORD_1
// de la route reconstitué par le champ « road » du fichier), si bien que les flaques restent alignées sur la surface voisine.
// UV : x = travers (0 à 1), y = long (0 à 1) ; CUSTOM0 = (longueur m, largeur m du maillage, graine, demi-largeur utile m).

uniform int ribbon_kind = 0;               // 0 joint, 1 patch, 2 stain, 3 skid, 4 manhole (rond ou grille), 5 crosswalk
uniform vec2 fade_range = vec2(120.0, 150.0);
global uniform float rg_offroad_wetness;

varying vec4 v_info;
varying float v_opacity;
varying vec3 v_across_view;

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
	v_across_view = normalize((MODELVIEW_MATRIX * vec4(TANGENT, 0.0)).xyz);
	// Léger rapprochement le long du rayon de vue (sans parallaxe) : le ruban, à 2 mm du sol, ne scintille pas au loin.
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 to_eye = CAMERA_POSITION_WORLD - world;
	float d = length(to_eye);
	VERTEX += to_eye / max(d, 1e-3) * (0.0004 * d);   // nœud à l'échelle 1, sans rotation : repère monde = repère modèle
	v_opacity = COLOR.r;
}

void fragment() {
	float length_m = v_info.x;
	float width_m = v_info.y;
	float seed = v_info.z;
	float a = UV.x * 2.0 - 1.0;                      // -1 à 1 en travers
	float along = UV.y * length_m;                   // mètres le long
	vec2 world_xz = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xz;

	vec3 albedo = vec3(0.1);
	float roughness = 0.8;
	float specular = 0.4;
	float alpha = 0.0;
	float slope = 0.0;                               // pente en travers, sert à la normale
	float metallic = 0.0;

	if (ribbon_kind == 0) {
		// Joint : creux de mastic au centre, arête écaillée de chaque côté. Largeur utile (m) dans CUSTOM0.w.
		float core = v_info.w / max(width_m, 1e-4);
		float dist = abs(a);
		float n_edge = rb_noise(vec2(along * 9.0, seed)) * 0.6 + rb_noise(vec2(along * 31.0 + 7.0, seed * 1.7)) * 0.4;
		float chip = core * (1.4 + 3.2 * n_edge);       // écaillage irrégulier, plus large par endroits
		float fine = rb_noise(world_xz * 140.0);
		float mastic = 1.0 - smoothstep(core * 0.8, core * 1.15, dist);
		float spall = (1.0 - smoothstep(core * 1.1, chip + 1e-4, dist)) * step(0.35, n_edge) * (0.55 + 0.45 * fine);
		albedo = mix(vec3(0.46, 0.45, 0.43), vec3(0.075, 0.07, 0.065), mastic);
		roughness = mix(0.92, 0.5, mastic);
		alpha = clamp(mastic * 0.95 + spall * 0.55, 0.0, 1.0) * v_opacity;
		slope = -sign(a) * (mastic * 1.4 - spall * 0.5) * (0.4 + 0.6 * smoothstep(0.0, 0.3, dist));
	} else if (ribbon_kind == 1) {
		// Réparation d'enrobé : rectangle aux bords irréguliers, plus sombre, gravillonné, fine ligne de joint tout autour.
		float edge = min(min(along, length_m - along), (1.0 - abs(a)) * width_m * 0.5);
		float wobble = (rb_noise(world_xz * 7.0 + seed) - 0.5) * 0.05;
		float inside = smoothstep(0.0, 0.03, edge + wobble);
		float seam = (1.0 - smoothstep(0.0, 0.02, abs(edge + wobble - 0.03))) * 0.5;
		float grit = rb_noise(world_xz * 90.0) * 0.6 + rb_noise(world_xz * 250.0) * 0.4;
		albedo = vec3(0.055, 0.056, 0.058) * (0.7 + 0.6 * grit);
		albedo = mix(albedo, vec3(0.02), seam);
		roughness = 0.82 - 0.1 * grit;
		alpha = inside * v_opacity;
		slope = -sign(a) * (1.0 - smoothstep(0.0, 0.05, edge)) * 0.35;
	} else if (ribbon_kind == 2) {
		// Tache d'huile : ellipse brune à bord déchiré, lustrée.
		vec2 q = vec2(a, (UV.y - 0.5) * 2.0);
		float r = length(q) + (rb_noise(world_xz * 6.0 + seed) - 0.5) * 0.45 + (rb_noise(world_xz * 25.0) - 0.5) * 0.12;
		float m = 1.0 - smoothstep(0.35, 0.95, r);
		albedo = vec3(0.028, 0.025, 0.022);
		roughness = mix(0.7, 0.3, m);
		specular = 0.55;
		alpha = m * 0.85 * v_opacity;
	} else if (ribbon_kind == 4) {
		// Fonte : plaque ronde (ruban aussi long que large) à cadre et reliefs, sinon grille à barreaux en travers.
		vec2 q = vec2(a * width_m, (UV.y * 2.0 - 1.0) * length_m) * 0.5;      // m depuis le centre
		float grit = rb_noise(world_xz * 120.0);
		float rust = rb_noise(world_xz * 11.0 + seed);
		albedo = mix(vec3(0.07, 0.068, 0.066), vec3(0.11, 0.075, 0.05), smoothstep(0.45, 0.85, rust)) * (0.75 + 0.5 * grit);
		metallic = 0.55;
		roughness = 0.5 + 0.25 * grit;
		float inside;
		if (length_m < width_m * 1.2) {
			float radius = width_m * 0.5;
			float r = length(q);
			inside = 1.0 - smoothstep(radius - 0.012, radius, r);
			float groove = 1.0 - smoothstep(0.004, 0.011, abs(r - radius * 0.8));
			vec2 cell = abs(fract(q * 14.0 + 0.5) - 0.5);
			float studs = step(r, radius * 0.72) * smoothstep(0.14, 0.24, min(cell.x, cell.y));
			albedo *= mix(1.0, 1.45, studs);
			albedo = mix(albedo, vec3(0.012), groove);
			slope = -sign(a) * groove * 0.6;
		} else {
			vec2 edge = vec2(width_m, length_m) * 0.5 - abs(q);
			inside = smoothstep(0.0, 0.01, min(edge.x, edge.y));
			float frame = 1.0 - smoothstep(0.035, 0.045, min(edge.x, edge.y));
			float slot = smoothstep(0.17, 0.24, abs(fract(q.y / 0.075) - 0.5)) * (1.0 - frame);
			albedo = mix(albedo * 1.2, vec3(0.004), slot);
			metallic *= 1.0 - slot;
			roughness = mix(roughness, 0.95, slot);
			specular = mix(specular, 0.05, slot);
		}
		alpha = inside * v_opacity;
	} else if (ribbon_kind == 5) {
		// Peinture de passage piéton ou de ligne d'arrêt : blanc sali, bords rongés, usure par plaques et grain d'enrobé qui perce.
		float edge = min(min(along, length_m - along), (1.0 - abs(a)) * width_m * 0.5);
		float wobble = (rb_noise(world_xz * 23.0 + seed) - 0.5) * 0.04;
		float wear = rb_noise(world_xz * 2.3 + seed) * 0.6 + rb_noise(world_xz * 9.0) * 0.4;
		float grain = rb_noise(world_xz * 110.0);
		float cover = smoothstep(0.18, 0.62, wear + (grain - 0.5) * 0.55);
		albedo = vec3(0.55, 0.54, 0.5) * (0.8 + 0.3 * rb_noise(world_xz * 4.0));
		roughness = 0.65 + 0.2 * grain;
		alpha = smoothstep(0.0, 0.015, edge + wobble) * cover * v_opacity;
	} else {
		// Trace : bande sombre, bords adoucis.
		albedo = vec3(0.02);
		roughness = 0.6;
		float streak = 0.55 + 0.45 * rb_noise(vec2(along * 1.3, seed)) + 0.25 * (rb_noise(world_xz * 60.0) - 0.5);
		float ends = smoothstep(0.0, 3.0, along) * smoothstep(0.0, 3.0, length_m - along);
		alpha = (1.0 - smoothstep(0.55, 1.0, abs(a))) * v_opacity * clamp(streak, 0.0, 1.0) * ends;
	}

	float to_camera = length(VERTEX);
	alpha *= 1.0 - smoothstep(fade_range.x, fade_range.y, to_camera);

	vec3 normal = NORMAL;
	if (road_valid(UV2)) {
		vec2 so = vec2(mod(UV2.x, rg_road_grid.w), UV2.y);
		if (!road_debug_apply(so, 0.0, albedo, roughness, specular)) {
			vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
			road_water_apply(so, world_pos, TIME, albedo, roughness, specular, normal, VIEW_MATRIX, 0.0);
			paved_wet_film(rg_offroad_wetness * road_water_uncovered(so), albedo, roughness);
		}
	} else {
		paved_wet_film(rg_offroad_wetness, albedo, roughness);
	}
	normal = normalize(normal + v_across_view * slope);

	ALBEDO = albedo;
	ALPHA = alpha;
	ROUGHNESS = roughness;
	METALLIC = metallic;
	SPECULAR = specular;
	NORMAL = normal;
}
