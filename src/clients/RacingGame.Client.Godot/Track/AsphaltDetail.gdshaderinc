// Détail d'asphalte : scan CC0 Poly Haven en pavage hexagonal (Mikkelsen, JCGT 11(2), 2022),
// variations larges et réparations. Appelé entre la base du matériau et road_state_apply.
// L'anti-crénelage spéculaire, le fondu au loin et le bruit de valeur viennent de SurfaceDetail.gdshaderinc.

#include "res://Track/SurfaceDetail.gdshaderinc"

uniform sampler2D asphalt_diff : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_nor : filter_linear_mipmap_anisotropic, repeat_enable;

const float ASPHALT_TILE = 0.5;            // tuiles par mètre (une tuile = 2 m)
const float ASPHALT_WEIGHT_POWER = 7.0;    // accentuation des poids hexagonaux
const float ASPHALT_LUM_BIAS = 0.6;        // poids accentués par la luminance
const float ASPHALT_GRAIN_EXPONENT = 0.8;  // exposant du rapport détail / moyenne
const float ASPHALT_LOCAL_MEAN_LOD = 2.0;  // niveaux de mip sous la pleine taille : moyenne locale retirée (4x4 texels restants)
const vec2 ASPHALT_RATIO_RANGE = vec2(0.6, 1.5);
const float ASPHALT_MARK_LUM = 0.55;       // au-dessus : marquage, la base reste à 80 %
const float ASPHALT_LARGE_LUM = 0.06;      // variation large de luminosité
const float ASPHALT_LARGE_ROUGH = 0.05;
const float ASPHALT_REPAIR_SIZE = 9.0;     // m
const float ASPHALT_REPAIR_SHARE = 0.12;
const float ASPHALT_REPAIR_DARK = 0.05;
const float ASPHALT_REPAIR_SMOOTH = 0.08;
const float ASPHALT_REPAIR_EDGE = 3.0;     // m
const float ASPHALT_KERB_SCALE = 0.3;

vec2 asphalt_hash22(vec2 p) { return surface_hash22(p); }
float asphalt_hash21(vec2 p) { return surface_hash21(p); }
float asphalt_value_noise(vec2 p) { return surface_value_noise(p); }

float asphalt_luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

// Une lecture d'un sommet hexagonal : rotation et décalage aléatoires, dérivées d'origine tournées.
void asphalt_vertex_read(vec2 uv, vec2 dx, vec2 dy, vec2 vertex, out vec3 color, out float rough, out vec2 normal_xy) {
	vec2 center = vec2(vertex.x, 0.57735027 * vertex.x + 0.86602540 * vertex.y) / (2.0 * sqrt(3.0));
	vec2 rnd = asphalt_hash22(vertex);
	float angle = 6.28318531 * rnd.x;
	float c = cos(angle);
	float s = sin(angle);
	mat2 rot = mat2(vec2(c, s), vec2(-s, c));
	vec2 st = rot * (uv - center) + center + rnd.yx * 7.0;
	vec2 sdx = rot * dx;
	vec2 sdy = rot * dy;
	color = textureGrad(asphalt_diff, st, sdx, sdy).rgb;
	// Passe-haut : la luminosité basse fréquence propre à chaque hexagone est retirée (sinon plaques de 2 m aux bords nets).
	ivec2 size = textureSize(asphalt_diff, 0);
	float lod = max(log2(float(max(size.x, size.y))) - ASPHALT_LOCAL_MEAN_LOD, 0.0);
	vec3 local_mean = textureLod(asphalt_diff, st, lod).rgb;
	vec3 global_mean = textureLod(asphalt_diff, vec2(0.5), 11.0).rgb;
	color = color * global_mean / max(local_mean, vec3(1e-3));
	rough = asphalt_luma(color);   // rugosité déduite de la luminance du scan : 6 lectures au lieu de 9 en Haut
	vec2 n = textureGrad(asphalt_nor, st, sdx, sdy).xy * 2.0 - 1.0;
	normal_xy = transpose(rot) * n;   // normales tournées avec leur lecture
}

void asphalt_detail(vec3 world_pos, vec3 base_albedo, inout vec3 albedo, inout float roughness, inout vec3 normal_ts_out, float kind) {
	float strength = kind > 0.5 ? ASPHALT_KERB_SCALE : 1.0;
	vec2 uv = world_pos.xz * ASPHALT_TILE;
	vec2 dx = dFdx(uv);
	vec2 dy = dFdy(uv);

	// Grille triangulaire (Mikkelsen) : trois sommets et leurs poids.
	vec2 grid = uv * 2.0 * sqrt(3.0);
	vec2 skewed = vec2(grid.x, -0.57735027 * grid.x + 1.15470054 * grid.y);
	vec2 base_id = floor(skewed);
	vec3 t = vec3(fract(skewed), 0.0);
	t.z = 1.0 - t.x - t.y;
	vec3 w;
	vec2 v1, v2, v3;
	if (t.z > 0.0) {
		w = vec3(t.z, t.y, t.x);
		v1 = base_id; v2 = base_id + vec2(0.0, 1.0); v3 = base_id + vec2(1.0, 0.0);
	} else {
		w = vec3(-t.z, 1.0 - t.y, 1.0 - t.x);
		v1 = base_id + vec2(1.0, 1.0); v2 = base_id + vec2(1.0, 0.0); v3 = base_id + vec2(0.0, 1.0);
	}
	// Une seule lecture en Haut : le sommet de poids maximal (les raccords sont adoucis par w^7 et le fondu au loin).
	vec2 vmax = (w.x >= w.y && w.x >= w.z) ? v1 : (w.y >= w.z ? v2 : v3);
	vec3 detail;
	float detail_rough;
	vec2 detail_n;
	asphalt_vertex_read(uv, dx, dy, vmax, detail, detail_rough, detail_n);

	vec3 mean = textureLod(asphalt_diff, vec2(0.5), 11.0).rgb;
	float mean_rough = asphalt_luma(mean);

	// Fondu au loin : le détail tend vers sa moyenne (pas de moiré).
	float fade = surface_detail_fade(uv);
	float live = (1.0 - fade) * strength;

	// La base garde les basses fréquences ; le scan porte le grain.
	vec3 ratio = clamp(detail / max(mean, vec3(1e-3)), vec3(ASPHALT_RATIO_RANGE.x), vec3(ASPHALT_RATIO_RANGE.y));
	vec3 grain = mix(vec3(1.0), pow(ratio, vec3(ASPHALT_GRAIN_EXPONENT)), live);
	vec3 detailed = base_albedo * grain;
	float marking = smoothstep(ASPHALT_MARK_LUM - 0.05, ASPHALT_MARK_LUM + 0.05, asphalt_luma(base_albedo)) * 0.8;
	albedo = mix(detailed, base_albedo, marking);

	roughness -= (detail_rough - mean_rough) * 0.6 * live;
	normal_ts_out = normalize(vec3(detail_n * live * 0.8, 1.0));

	// Variations larges : deux octaves de bruit de valeur (140 m, 37 m).
	vec2 p = world_pos.xz;
	float large = mix(asphalt_value_noise(p / 140.0), asphalt_value_noise(p / 37.0 + 17.3), 0.4) - 0.5;
	float large_r = mix(asphalt_value_noise(p / 140.0 + 41.7), asphalt_value_noise(p / 37.0 + 3.1), 0.4) - 0.5;
	albedo *= 1.0 + 2.0 * ASPHALT_LARGE_LUM * large;
	roughness += 2.0 * ASPHALT_LARGE_ROUGH * large_r;

	// Réparations : Voronoï de 9 m, 12 % des cellules plus sombres et plus lisses, bord adouci de 0,4 m.
	vec2 q = p / ASPHALT_REPAIR_SIZE;
	vec2 qi = floor(q);
	float d1 = 1e3, d2 = 1e3;
	float rep1 = 0.0, rep2 = 0.0;
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 cell = qi + vec2(float(i), float(j));
			vec2 pt = cell + asphalt_hash22(cell + 91.7);
			float d = distance(q, pt);
			float rep = asphalt_hash21(cell + 7.3) < ASPHALT_REPAIR_SHARE ? 1.0 : 0.0;
			if (d < d1) { d2 = d1; rep2 = rep1; d1 = d; rep1 = rep; }
			else if (d < d2) { d2 = d; rep2 = rep; }
		}
	}
	float edge = smoothstep(0.0, ASPHALT_REPAIR_EDGE, (d2 - d1) * 0.5 * ASPHALT_REPAIR_SIZE);
	float repair = mix(0.5 * (rep1 + rep2), rep1, edge);
	albedo *= 1.0 - ASPHALT_REPAIR_DARK * repair;
	roughness -= ASPHALT_REPAIR_SMOOTH * repair;

	// Anti-crénelage spéculaire (Kaplanyan et Hoffman, 2016).
	surface_specular_aa(roughness, normal_ts_out);
}

// Applique la normale de détail (repère tangent monde xz) à une normale en espace vue.
vec3 asphalt_perturb(vec3 normal_view, vec3 vertex, vec2 uv_world, vec3 detail_ts) {
	vec2 uv = uv_world * ASPHALT_TILE;
	vec3 dp1 = dFdx(vertex);
	vec3 dp2 = dFdy(vertex);
	vec2 duv1 = dFdx(uv);
	vec2 duv2 = dFdy(uv);
	vec3 n = normalize(normal_view);
	vec3 dp2perp = cross(dp2, n);
	vec3 dp1perp = cross(n, dp1);
	vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
	vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
	float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
	return normalize(mat3(t * scale, b * scale, n) * detail_ts);
}
