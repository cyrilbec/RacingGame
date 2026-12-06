// Détail de surface partagé.
// Toujours : bruit de valeur, anti-crénelage spéculaire (Kaplanyan et Hoffman, 2016) et fondu du détail au loin,
// repris par AsphaltDetail.gdshaderinc. Avec SURFACE_FAMILY défini avant l'inclusion : projection biplanaire
// (Quilez, 2020) du détail des familles hors route (béton, métal, pneus), utilisée par TrackSurface.
#ifndef SURFACE_DETAIL_INC
#define SURFACE_DETAIL_INC

const float SURFACE_SIGMA_MAX = 0.18;

vec2 surface_hash22(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.xx + q.yz) * q.zy);
}

float surface_hash21(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float surface_value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(surface_hash21(i), surface_hash21(i + vec2(1.0, 0.0)), f.x),
		mix(surface_hash21(i + vec2(0.0, 1.0)), surface_hash21(i + vec2(1.0)), f.x), f.y);
}

// Fondu au loin : 0 près, 1 quand le détail dépasse la résolution de l'écran (uv en tuiles) ; le détail tend alors vers sa moyenne.
float surface_detail_fade(vec2 uv) {
	return smoothstep(0.3, 0.6, length(fwidth(uv)));
}

// Anti-crénelage spéculaire : la variance des normales voisines s'ajoute à la rugosité.
void surface_specular_aa(inout float roughness, vec3 n) {
	vec3 dnx = dFdx(n);
	vec3 dny = dFdy(n);
	float sigma2 = min(2.0 * (dot(dnx, dnx) + dot(dny, dny)), SURFACE_SIGMA_MAX);
	roughness = sqrt(min(roughness * roughness + sigma2, 1.0));
	roughness = clamp(roughness, 0.04, 1.0);
}

#ifdef SURFACE_FAMILY

uniform sampler2D family_diff : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D family_nor : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D family_rough : filter_linear_mipmap_anisotropic, repeat_enable;
uniform int family = 0;                       // 0 béton, 1 métal, 2 pneus, 4 tôle, 5 toile, 6 crépi (procéduraux : 2, 4, 5, 6)
uniform float family_tile = 2.0;              // m par tuile
uniform float family_strength = 0.7;          // force du détail
uniform float family_porosity = 1.0;          // sensibilité à la pluie
uniform float family_streak = 0.0;            // coulures et salissures verticales (0 : aucune)
uniform vec4 family_rough_curve = vec4(0.95, 0.35, 0.55, 0.95);   // rugosité de base = clamp(a - b * lum, lo, hi)

// Murs béton (clé walls de materials_look.json ; tout à 0 : sans effet).
uniform float wall_albedo_max = 0.0;          // luminance linéaire vers laquelle le blanc est ramené (0 : inchangé)
uniform float wall_joint_spacing = 0.0;       // m entre joints de blocs (0 : mur non traité)
uniform float wall_top = 1.05;                // m au-dessus du sol : arête écaillée
uniform float wall_wear = 1.0;                // force des éclats, coulures de joint, traces
uniform sampler2D wall_ground : filter_linear, repeat_disable;   // altitude de la chaussée voisine (m)
uniform vec4 wall_ground_rect = vec4(0.0);    // x, z mini ; inverses de l'étendue en x et z (0 : pas de traces à hauteur de roue)

const float WALL_ALBEDO_KNEE = 0.2;
const float WALL_JOINT_HALF_WIDTH = 0.008;    // m

const float SURFACE_GRAIN_EXPONENT = 0.6;
const vec2 SURFACE_RATIO_RANGE = vec2(0.7, 1.4);
const float SURFACE_MARK_LUM = 0.7;           // au-dessus : marquage ou publicité, la base reste à 80 %
const float SURFACE_LARGE_PERIOD = 23.0;      // m
const float SURFACE_LARGE_LUM = 0.05;
const float SURFACE_TYRE_PERIOD = 0.08;       // m
const float SURFACE_WET_DARKEN = 0.6;
const float SURFACE_WET_ROUGHNESS = 0.12;
const float SURFACE_CORRUGATION_PERIOD = 0.11; // m, onde de la tôle ondulée
const float SURFACE_WEAVE_PERIOD = 0.004;      // m, trame de la toile
const float SURFACE_STUCCO_PERIOD = 0.05;      // m, grain du crépi

bool surface_family_procedural() { return family == 2 || family == 4 || family == 5 || family == 6; }

float surface_luma709(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

vec3 surface_axis(int i) { return vec3(float(i == 0), float(i == 1), float(i == 2)); }

// Bruit de valeur et sa dérivée (x : valeur, yz : gradient).
vec3 surface_noised(vec2 x) {
	vec2 i = floor(x);
	vec2 f = fract(x);
	vec2 u = f * f * (3.0 - 2.0 * f);
	vec2 du = 6.0 * f * (1.0 - f);
	float a = surface_hash21(i);
	float b = surface_hash21(i + vec2(1.0, 0.0));
	float c = surface_hash21(i + vec2(0.0, 1.0));
	float d = surface_hash21(i + vec2(1.0, 1.0));
	return vec3(a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y,
		du * (vec2(b - a, c - a) + (a - b - c + d) * u.yx));
}

// Une lecture de détail dans un plan de projection (uv en tuiles) : couleur, rugosité, normale tangente xy.
void surface_family_read(vec2 uv, vec2 dx, vec2 dy, out vec3 color, out float rough, out vec2 normal_xy) {
	if (family == 2) {
		// Pneus : bruit de valeur de 8 cm, deux octaves ; hauteur et gradient donnent la normale.
		vec2 q = uv * (family_tile / SURFACE_TYRE_PERIOD);
		vec3 n1 = surface_noised(q);
		vec3 n2 = surface_noised(q * 2.3 + 11.7);
		color = vec3(1.0);
		rough = 0.5;
		normal_xy = -(n1.yz + 0.5 * n2.yz);
	} else if (family == 4) {
		// Tôle ondulée : sinusoïde de 11 cm sur la première coordonnée du plan, légère variation de ton le long des nervures.
		vec2 q = uv * (family_tile / SURFACE_CORRUGATION_PERIOD);
		color = vec3(1.0 + 0.05 * (surface_value_noise(vec2(q.x * 0.5, q.y * 0.02)) - 0.5));
		rough = 0.5;
		normal_xy = vec2(-0.9 * cos(6.2831853 * q.x), 0.0);
	} else if (family == 5) {
		// Toile : trame croisée de 4 mm (deux sinusoïdes), relief très faible.
		vec2 q = uv * (family_tile / SURFACE_WEAVE_PERIOD);
		float a = sin(6.2831853 * q.x), b = sin(6.2831853 * q.y);
		color = vec3(1.0 + 0.03 * a * b);
		rough = 0.5;
		normal_xy = 0.25 * vec2(cos(6.2831853 * q.x) * b, cos(6.2831853 * q.y) * a);
	} else if (family == 6) {
		// Crépi : grain de valeur de 5 cm, deux octaves.
		vec2 q = uv * (family_tile / SURFACE_STUCCO_PERIOD);
		vec3 n1 = surface_noised(q);
		vec3 n2 = surface_noised(q * 2.7 + 5.3);
		color = vec3(0.85 + 0.3 * (0.65 * n1.x + 0.35 * n2.x));
		rough = 0.5;
		normal_xy = -(n1.yz + 0.6 * n2.yz) * 0.6;
	} else {
		color = textureGrad(family_diff, uv, dx, dy).rgb;
		rough = textureGrad(family_rough, uv, dx, dy).r;
		normal_xy = textureGrad(family_nor, uv, dx, dy).xy * 2.0 - 1.0;
	}
}

// Bande [lo, hi] à bords adoucis.
float surface_band(float x, float lo, float hi, float soft) {
	return smoothstep(lo - soft, lo + soft, x) * (1.0 - smoothstep(hi - soft, hi + soft, x));
}

// Mur béton : joints, éclats des arêtes, coulures sous les joints, traces de pneus et de peinture à hauteur de roue.
// face : normale géométrique monde ; stable sur une facette, contrairement à la normale lissée.
void surface_wall_detail(vec3 pos, vec3 face, inout vec3 albedo, inout float roughness) {
	float vertical = 1.0 - smoothstep(0.3, 0.7, abs(face.y));
	// Coordonnée le long du mur : axe monde dominant, sans dérive dans les courbes.
	float along = abs(face.x) > abs(face.z) ? pos.z : pos.x;
	float footprint = max(length(fwidth(pos)), 1e-4);
	float near = 1.0 - smoothstep(0.03, 0.12, footprint);
	float cell = along / wall_joint_spacing;
	float joint_dist = abs(cell - floor(cell + 0.5)) * wall_joint_spacing;
	float joint = (1.0 - smoothstep(WALL_JOINT_HALF_WIDTH, WALL_JOINT_HALF_WIDTH + footprint, joint_dist))
		* min(1.0, 2.0 * WALL_JOINT_HALF_WIDTH / footprint);
	// Ton propre à chaque bloc.
	albedo *= 1.0 + 0.14 * (surface_hash21(vec2(floor(cell), 3.7)) - 0.5);

	bool grounded = wall_ground_rect.z > 0.0;
	float h = 0.0;
	if (grounded) {
		h = pos.y - textureLod(wall_ground, (pos.xz - wall_ground_rect.xy) * wall_ground_rect.zw, 0.0).r;
		grounded = h > -0.5 && h < 4.0;
	}

	// Éclats : le long des joints et de l'arête haute, béton frais plus clair au creux plus sombre.
	float edge = 1.0 - smoothstep(0.01, 0.07, joint_dist);
	if (grounded) edge = max(edge, surface_band(h, wall_top - 0.07, wall_top + 0.03, 0.02));
	float chip_noise = surface_value_noise(vec2(along * 23.0, pos.y * 27.0)) * 0.65 + surface_value_noise(vec2(along * 61.0 + 4.0, pos.y * 53.0)) * 0.35;
	float chip = edge * smoothstep(0.58, 0.68, chip_noise) * near * wall_wear;
	albedo *= mix(1.0, mix(0.55, 1.25, smoothstep(0.68, 0.8, chip_noise)), chip);
	roughness = mix(roughness, 0.95, chip);

	// Coulures sous les joints.
	float drip = (1.0 - smoothstep(0.02, 0.2, joint_dist)) * surface_value_noise(vec2(along * 31.0, pos.y * 1.3));
	albedo *= 1.0 - 0.35 * wall_wear * vertical * drip;
	albedo *= 1.0 - 0.7 * joint;

	if (!grounded) return;
	// Salissure du pied.
	albedo *= 1.0 - 0.3 * wall_wear * vertical * (1.0 - smoothstep(0.0, 0.25, h));
	// Traces de pneus : arcs noirs étirés, par tronçons.
	float wavy = h + 0.12 * (surface_value_noise(vec2(along * 0.45, 1.3)) - 0.5);
	float patches = smoothstep(0.52, 0.75, surface_value_noise(vec2(along * 0.22, 9.0)));
	float lines = smoothstep(0.45, 0.8, surface_value_noise(vec2(along * 0.9, wavy * 34.0)));
	float tyre = surface_band(wavy, 0.2, 0.62, 0.06) * patches * mix(0.4, lines, near) * wall_wear * vertical;
	albedo = mix(albedo, vec3(0.025), 0.85 * tyre);
	roughness = mix(roughness, 0.6, tyre);
	// Frottements de peinture : rouge, bleu, jaune ou blanc, rares.
	float segment = floor(along / 7.0);
	float pick = surface_hash21(vec2(segment, 17.0));
	if (pick < 0.22) {
		float t = fract(along / 7.0);
		float base_h = 0.3 + 0.35 * surface_hash21(vec2(segment, 5.0));
		float scrape = surface_band(h + 0.08 * (t - 0.5), base_h - 0.04, base_h + 0.04, 0.025)
			* surface_band(t, 0.2, 0.8, 0.18) * smoothstep(0.3, 0.7, surface_value_noise(vec2(along * 2.5, h * 70.0)));
		vec3 paint = pick < 0.07 ? vec3(0.35, 0.02, 0.02) : (pick < 0.13 ? vec3(0.02, 0.06, 0.3) : (pick < 0.18 ? vec3(0.55, 0.35, 0.02) : vec3(0.6)));
		albedo = mix(albedo, paint, 0.8 * scrape * wall_wear * vertical * near);
	}
}

// Détail d'une famille hors route : albedo et rugosité modulés, normale de détail en repère monde.
// pos, n : position et normale monde ; base_albedo : albedo de base (texture x couleur) ; wet : rg_offroad_wetness.
void surface_family_detail(vec3 pos, vec3 n, vec3 base_albedo, float wet, out vec3 albedo, out float roughness, out vec3 detail_normal) {
	// Fin du blanc brûlé : compression monotone des hautes luminances, les teintes sombres restent.
	if (wall_albedo_max > 0.0) {
		float source = surface_luma709(base_albedo);
		if (source > WALL_ALBEDO_KNEE)
			base_albedo *= (WALL_ALBEDO_KNEE + (source - WALL_ALBEDO_KNEE) * (wall_albedo_max - WALL_ALBEDO_KNEE) / (1.0 - WALL_ALBEDO_KNEE)) / source;
	}
	vec3 p = pos / family_tile;
	vec3 dpdx = dFdx(p);
	vec3 dpdy = dFdy(p);
	vec3 an = abs(n);
	ivec3 ma = (an.x > an.y && an.x > an.z) ? ivec3(0, 1, 2) : ((an.y > an.z) ? ivec3(1, 2, 0) : ivec3(2, 0, 1));
	ivec3 mi = (an.x < an.y && an.x < an.z) ? ivec3(0, 1, 2) : ((an.y < an.z) ? ivec3(1, 2, 0) : ivec3(2, 0, 1));
	ivec3 me = ivec3(3) - mi - ma;
	vec2 w = pow(vec2(an[ma.x], an[me.x]), vec2(8.0));
	w /= max(w.x + w.y, 1e-4);

	vec2 uv_a = vec2(p[ma.y], p[ma.z]);
	vec2 uv_b = vec2(p[me.y], p[me.z]);
	vec3 color_a, color_b;
	float rough_a, rough_b;
	vec2 nxy_a, nxy_b;
	surface_family_read(uv_a, vec2(dpdx[ma.y], dpdx[ma.z]), vec2(dpdy[ma.y], dpdy[ma.z]), color_a, rough_a, nxy_a);
	surface_family_read(uv_b, vec2(dpdx[me.y], dpdx[me.z]), vec2(dpdy[me.y], dpdy[me.z]), color_b, rough_b, nxy_b);
	vec3 detail = color_a * w.x + color_b * w.y;
	float detail_rough = rough_a * w.x + rough_b * w.y;

	// Fondu au loin : le bruit des pneus a une période plus courte que la tuile.
	float fade_scale = 1.0;
	if (family == 2) fade_scale = family_tile / SURFACE_TYRE_PERIOD;
	else if (family == 4) fade_scale = family_tile / SURFACE_CORRUGATION_PERIOD;
	else if (family == 5) fade_scale = family_tile / SURFACE_WEAVE_PERIOD;
	else if (family == 6) fade_scale = family_tile / SURFACE_STUCCO_PERIOD;
	float live = 1.0 - surface_detail_fade(uv_a * fade_scale);

	// Albedo : la base garde les basses fréquences, le détail porte le grain ; les zones claires (marquages, publicités) gardent la base.
	vec3 mean = surface_family_procedural() ? vec3(1.0) : textureLod(family_diff, vec2(0.5), 11.0).rgb;
	vec3 grain = clamp(pow(detail / max(mean, vec3(1e-3)), vec3(SURFACE_GRAIN_EXPONENT)), vec3(SURFACE_RATIO_RANGE.x), vec3(SURFACE_RATIO_RANGE.y));
	vec3 detailed = base_albedo * mix(vec3(1.0), grain, live * family_strength);
	float lum = surface_luma709(base_albedo);
	float marking = smoothstep(SURFACE_MARK_LUM - 0.05, SURFACE_MARK_LUM + 0.05, lum) * 0.8;
	albedo = mix(detailed, base_albedo, marking);
	albedo *= 1.0 + 2.0 * SURFACE_LARGE_LUM * (surface_value_noise(pos.xz / SURFACE_LARGE_PERIOD + vec2(pos.y / 17.0)) - 0.5);

	// Coulures : traînées verticales sombres sur les faces verticales, plus marquées vers le bas ; hors famille procédurale seulement par clé du circuit.
	if (family_streak > 0.0) {
		float vertical = 1.0 - smoothstep(0.2, 0.6, abs(n.y));
		float along = dot(pos.xz, vec2(-n.z, n.x)) / max(length(n.xz), 1e-3);
		float streak = surface_value_noise(vec2(along * 3.0, pos.y * 0.35)) * 0.6 + surface_value_noise(vec2(along * 11.0, pos.y * 0.9 + 7.0)) * 0.4;
		streak = smoothstep(0.45, 0.85, streak);
		float soil = 0.5 + 0.5 * surface_value_noise(vec2(pos.y * 1.7, along * 0.8 + 3.1));
		albedo *= 1.0 - family_streak * vertical * (0.75 * streak + 0.25 * soil);
	}

	// Rugosité : formule de la famille, modulée par la rugosité du détail.
	float base_rough = clamp(family_rough_curve.x - family_rough_curve.y * lum, family_rough_curve.z, family_rough_curve.w);
	roughness = clamp(base_rough * mix(1.0, detail_rough / 0.5, live), 0.05, 1.0);

	if (wall_joint_spacing > 0.0) {
		vec3 face = cross(dpdx, dpdy);
		surface_wall_detail(pos, dot(face, face) > 0.0 ? normalize(face) : n, albedo, roughness);
	}

	// Normale : whiteout dans chacun des deux plans, mélange pondéré.
	vec2 t_a = nxy_a * live * family_strength;
	vec2 t_b = nxy_b * live * family_strength;
	vec3 n_a = n + surface_axis(ma.y) * t_a.x + surface_axis(ma.z) * t_a.y;
	vec3 n_b = n + surface_axis(me.y) * t_b.x + surface_axis(me.z) * t_b.y;
	detail_normal = normalize(n_a * w.x + n_b * w.y);
	surface_specular_aa(roughness, detail_normal);

	// Mouillé : plus sombre selon la porosité, plus lisse surtout sur les faces tournées vers le ciel.
	float up = clamp(n.y, 0.0, 1.0);
	albedo *= mix(1.0, SURFACE_WET_DARKEN, wet * family_porosity);
	roughness = mix(roughness, SURFACE_WET_ROUGHNESS, wet * (0.5 + 0.5 * up) * 0.85);
}

#endif // SURFACE_FAMILY

#endif // SURFACE_DETAIL_INC
