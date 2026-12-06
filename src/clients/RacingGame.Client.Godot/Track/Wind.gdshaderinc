// Mouvement de la végétation au vent (contrat-shader.md) : globales écrites une fois par image par WindField.
// rg_wind = (direction x, direction z, U vitesse avec rafales, Um vitesse moyenne) ; rg_wind_scroll = défilement des rafales (m, x/z).
// Les fréquences sont constantes : seules les amplitudes suivent le vent. Calme (U = 0) : immobile.
global uniform vec4 rg_wind;
global uniform vec2 rg_wind_scroll;
// Souffle des voitures (contrat-souffle.md) : rg_wake 8x2 RGBAF (ligne 0 : position, V ; ligne 1 : direction), rg_wake_count voitures.
global uniform sampler2D rg_wake : filter_nearest, repeat_disable;
global uniform int rg_wake_count;

float rgw_hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

// Bruit de valeur lissé, dans [-1 ; 1].
float rgw_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float v = mix(mix(rgw_hash(i), rgw_hash(i + vec2(1.0, 0.0)), u.x), mix(rgw_hash(i + vec2(0.0, 1.0)), rgw_hash(i + vec2(1.0, 1.0)), u.x), u.y);
	return v * 2.0 - 1.0;
}

// Rafale locale : 1 + 0,35 bruit((pied - défilement) / 35 m).
float rgw_gust(vec3 foot) {
	return 1.0 + 0.35 * rgw_noise((foot.xz - rg_wind_scroll) / 35.0);
}

// r = clamp(U gust / 18 ; 0 ; 1,4).
float rgw_r(vec3 foot) {
	return clamp(rg_wind.z * rgw_gust(foot) / 18.0, 0.0, 1.4);
}

// Phase du pied : hash de la maille de 6 m.
float rgw_phase(vec3 foot) {
	return rgw_hash(floor(foot.xz / 6.0)) * TAU;
}

// Déplacement du tronc (mètres, le long du vent) à la hauteur y d'un arbre de hauteur h (mètres monde).
float rgw_trunk(vec3 foot, float y, float h, float time) {
	float q = clamp(rg_wind.z, 0.0, 1.0);
	float r = rgw_r(foot);
	float a = clamp(y / max(h, 0.1), 0.0, 1.0);
	a *= a;
	float f = clamp(1.6 / sqrt(max(h, 0.1)), 0.2, 1.2);
	return a * q * h * (0.035 * pow(r, 1.5) + 0.015 * (0.15 + r) * sin(TAU * f * time + rgw_phase(foot)));
}

// Frémissement d'une feuille (mètres, le long de la normale), fondu entre 40 et 70 m de la caméra.
float rgw_leaf(vec3 foot, vec3 world, float cam_distance, float time) {
	float q = clamp(rg_wind.z, 0.0, 1.0);
	float r = rgw_r(foot);
	float fade = 1.0 - smoothstep(40.0, 70.0, cam_distance);
	return fade * q * (0.004 + 0.035 * r) * sin(TAU * 4.0 * time + dot(world, vec3(7.1, 5.3, 6.7)));
}

// Souffle des voitures : déplacement monde (m, borné à 0,35) d'un point au pied foot, de poids w (herbe (y/h)², arbres et cartes
// clamp(1 - y/4) clamp(y/0,3) ; écorce 0). Compte nul ou w nul : aucune boucle. À appeler seulement si le pied est à moins de 60 m de la caméra.
vec3 rgw_wake(vec3 foot, float w, float time) {
	vec3 total = vec3(0.0);
	if (rg_wake_count <= 0 || w <= 0.0) return total;
	for (int i = 0; i < min(rg_wake_count, 8); i++) {
		vec4 pv = texelFetch(rg_wake, ivec2(i, 0), 0);
		vec3 n = texelFetch(rg_wake, ivec2(i, 1), 0).xyz;
		n = vec3(n.x, 0.0, n.z);
		float nl = length(n);
		if (nl < 1e-3) continue;
		n /= nl;
		float v = pv.w;
		vec3 rel = vec3(foot.x - pv.x, 0.0, foot.z - pv.z);
		float s = -dot(rel, n);
		float reach = min(v, 40.0);
		if (s < -2.0 || s > reach) continue;
		vec3 perp = rel - n * dot(rel, n);
		float l2 = dot(perp, perp);
		float q = clamp(v / 70.0, 0.0, 1.0);
		float k = q * q * exp(-l2 / 18.0) * (1.0 - clamp(s / max(reach, 1e-3), 0.0, 1.0));
		vec3 lateral = perp / max(sqrt(l2), 1e-3);
		vec3 dir = normalize(0.6 * n + 0.4 * lateral);
		total += 0.25 * k * w * (0.6 + 0.4 * sin(TAU * 6.0 * time + s)) * dir;
	}
	float len = length(total);
	return len > 0.35 ? total * (0.35 / len) : total;
}

// Poids de souffle d'un feuillage à la hauteur y (m) au-dessus du pied.
float rgw_wake_weight(float y) {
	return clamp(1.0 - y / 4.0, 0.0, 1.0) * clamp(y / 0.3, 0.0, 1.0);
}

// Branches : x = le long du vent, y = vertical (mètres), poids bw = UV2.x, phase p = UV2.y ; fondu entre 120 et 180 m de la caméra.
vec2 rgw_branch(vec3 foot, vec2 wind_uv, float cam_distance, float time) {
	float q = clamp(rg_wind.z, 0.0, 1.0);
	float r = rgw_r(foot);
	float bw2 = wind_uv.x * wind_uv.x;
	float fade = 1.0 - smoothstep(120.0, 180.0, cam_distance);
	float ph = rgw_phase(foot);
	float k = fade * r * q * bw2;
	return vec2(0.18 * k * sin(TAU * 1.3 * time + TAU * wind_uv.y + ph), 0.08 * k * sin(TAU * 1.7 * time + 2.0 * TAU * wind_uv.y + ph));
}
