shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

// Arbres 3D de VegetationField : feuillage (Leaves, Moss) en alpha haché ou à seuil, écorce (Bark) opaque.
// COLOR porte l'occlusion cuite dans le modèle. Fondu entre niveaux : rejet tramé par INSTANCE_CUSTOM.x (1 = plein).
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool use_normal = false;
uniform bool leaf = true;
// Essences dont les normales de cartes mêlent touffe et couronne et valent pour les deux faces (species.json).
uniform bool fixed_card_normals = false;
uniform bool use_hash = true;
uniform bool wind = false;
// Souffle des voitures (WindWake) : feuillage seulement.
uniform bool wake = false;
// Branches (UV2 = poids, phase) : coupées par WindBranches ; un modèle sans UV2 donne (0 ; 0), donc aucun mouvement.
uniform bool wind_branches = true;
uniform float height_m = 10.0;
uniform float roughness_value : hint_range(0.0, 1.0) = 0.9;
uniform float specular_value : hint_range(0.0, 1.0) = 0.2;
uniform float backlight_scale = 0.45;
// Gain d'alpha par niveau de mipmap : compense la couverture perdue par la moyenne des mipmaps.
uniform float alpha_mip_scale = 0.25;
// Alpha rejeté sous ce seuil, sans trame (0 : rien ne change).
uniform float alpha_floor : hint_range(0.0, 0.45) = 0.0;
// Matrice de couleur vegetation.foliage (contrat) des feuilles, identité par défaut.
uniform mat3 color_tone = mat3(1.0);

#include "res://Track/Wind.gdshaderinc"
#include "res://Track/Season.gdshaderinc"

varying float fade;
varying float outgoing;
// Saisons : hachage de l'arbre (position du pied) et de la carte de feuillage (sommet de tête du triangle, plat).
varying flat float tree_h;
varying flat float card_h;

float bayer4(vec2 frag) {
	ivec2 p = ivec2(frag) & ivec2(3);
	int i = p.x + p.y * 4;
	const float m[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void vertex() {
	fade = INSTANCE_CUSTOM.x;
	outgoing = INSTANCE_CUSTOM.y;
	tree_h = rgs_hash(MODEL_MATRIX[3].xyz);
	card_h = rgs_hash(floor(VERTEX * 4.0) + vec3(7.3));
	if (wind) {
		// Tronc : le pied reste fixe, la cime se penche et oscille (Wind.gdshaderinc). L'écorce suit sans frémir.
		vec3 foot = MODEL_MATRIX[3].xyz;
		float sc = length(MODEL_MATRIX[1].xyz);
		float y = VERTEX.y * sc;
		float d = rgw_trunk(foot, y, height_m * sc, TIME);
		vec3 move = vec3(rg_wind.x, 0.0, rg_wind.y) * d;
		move.y -= d * d / (2.0 * max(y, 1.0));
		if (leaf) {
			vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
			float dist = length(INV_VIEW_MATRIX[3].xyz - world);
			move += normalize(mat3(MODEL_MATRIX) * NORMAL) * rgw_leaf(foot, world, dist, TIME);
		}
		if (wind_branches) {
			vec3 bworld = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
			float bdist = length(INV_VIEW_MATRIX[3].xyz - bworld);
			vec2 br = rgw_branch(foot, UV2, bdist, TIME);
			move += vec3(rg_wind.x, 0.0, rg_wind.y) * br.x + vec3(0.0, br.y, 0.0);
		}
		VERTEX += inverse(mat3(MODEL_MATRIX)) * move;
	}
	// Souffle des voitures (contrat-souffle.md) : feuillage seulement (écorce : poids nul), pieds à moins de 60 m de la caméra.
	if (wake && leaf && rg_wake_count > 0) {
		vec3 wfoot = MODEL_MATRIX[3].xyz;
		if (length(INV_VIEW_MATRIX[3].xyz - wfoot) < 60.0)
			VERTEX += inverse(mat3(MODEL_MATRIX)) * rgw_wake(wfoot, rgw_wake_weight(VERTEX.y * length(MODEL_MATRIX[1].xyz)), TIME);
	}
}

void fragment() {
	// Tramage complémentaire : le nouveau niveau garde les pixels sous le seuil, le niveau quitté les autres.
	if (fade < 1.0) {
		float b = bayer4(FRAGCOORD.xy);
		if (outgoing > 0.5 ? b <= fade : b > fade) discard;
	}
	// Saisons : la carte tombe si son hachage dépasse le feuillage restant.
	if (leaf && season_on && card_h >= rgs_leaf(tree_h)) discard;
	vec4 base = texture(albedo_tex, UV);
	// Le moteur retourne la normale au revers d'une carte (cull_disabled) : gardé tel quel, sauf fixed_card_normals qui l'annule.
	vec3 normal = fixed_card_normals && !FRONT_FACING ? -NORMAL : NORMAL;
	if (use_normal) {
		// Repère tangent déduit des dérivées d'écran : le GLB n'a pas de tangentes.
		vec3 sampled = texture(normal_tex, UV).xyz * 2.0 - 1.0;
		vec3 dp1 = dFdx(VERTEX);
		vec3 dp2 = dFdy(VERTEX);
		vec2 duv1 = dFdx(UV);
		vec2 duv2 = dFdy(UV);
		vec3 n = normalize(normal);
		vec3 dp2perp = cross(dp2, n);
		vec3 dp1perp = cross(n, dp1);
		vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
		vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
		float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
		normal = normalize(mat3(t * scale, b * scale, n) * normalize(sampled));
	}
	ALBEDO = rgs_color(leaf ? rgs_summer(base.rgb, UV) : base.rgb, tree_h) * COLOR.rgb;
	if (leaf) {
		ALBEDO = max(color_tone * ALBEDO, vec3(0.0));
		// Les mipmaps moyennent l'alpha : de loin, le feuillage deviendrait translucide et ne se remplirait que de près.
		// L'alpha est regonflé selon le niveau de mipmap, puis sa transition est resserrée à un pixel autour du seuil.
		vec2 texel = UV * vec2(textureSize(albedo_tex, 0));
		vec2 tx = dFdx(texel);
		vec2 ty = dFdy(texel);
		float lod = max(0.0, 0.5 * log2(max(dot(tx, tx), dot(ty, ty))));
		float a = base.a * (1.0 + lod * alpha_mip_scale);
		a = clamp((a - 0.5) / max(fwidth(a), 1e-4) + 0.5, 0.0, 1.0);
		a = clamp((a - alpha_floor) / (1.0 - 2.0 * alpha_floor), 0.0, 1.0);
		ALPHA = use_hash ? a : step(0.5, a);
		ALPHA_HASH_SCALE = 1.0;
		BACKLIGHT = ALBEDO * backlight_scale;
	}
	NORMAL = normal;
	ROUGHNESS = roughness_value;
	SPECULAR = specular_value;
}
