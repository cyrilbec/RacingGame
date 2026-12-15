// Corps commun de Foliage.gdshader (une face) et FoliageTwoSided.gdshader (double face, comme les plans d'arbres des GLB).
// Arbres en plans d'AC : reprend le BaseMaterial3D du GLB (albedo, couleur, UV, normale, rugosité),
// alpha haché, lumière traversante (BACKLIGHT) et mouvement au vent publié (contrat-shader.md, Wind.gdshaderinc) :
// tronc piloté par (hauteur au-dessus du pied, hauteur de la composante connexe) écrites au chargement, frémissement des feuilles.

#include "res://Track/Wind.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform mat3 color_tone = mat3(1.0);   // matrice de couleur vegetation.foliage (contrat), identité par défaut
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_scale : hint_range(-16.0, 16.0) = 1.0;
uniform bool use_normal = false;
uniform bool use_vertex_color = false;
uniform float roughness_value : hint_range(0.0, 1.0) = 1.0;
uniform float metallic_value : hint_range(0.0, 1.0) = 0.0;
uniform float specular_value : hint_range(0.0, 1.0) = 0.5;
uniform float backlight_scale = 0.45;
// Ancrage écrit par StageMaterials.ApplyFoliage : (hauteur au-dessus du pied, hauteur de la composante) en UV2 (0) ou CUSTOM0 (1).
uniform int anchor_slot = 0;
// Souffle des voitures (WindWake).
uniform bool wake_on = false;

void vertex() {
	vec2 anchor = anchor_slot == 1 ? CUSTOM0.xy : UV2;
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float sc = length(MODEL_MATRIX[1].xyz);
	float y = anchor.x * sc;
	float h = anchor.y * sc;
	vec3 foot = vec3(world.x, world.y - y, world.z);
	float dist = length(INV_VIEW_MATRIX[3].xyz - world);
	// Feuilles : frémissement le long de la normale.
	vec3 move = normalize(mat3(MODEL_MATRIX) * NORMAL) * rgw_leaf(foot, world, dist, TIME);
	// Tronc : composante de moins de 0,5 m = frémissement seul.
	if (h >= 0.5) {
		float d = rgw_trunk(foot, y, h, TIME);
		move += vec3(rg_wind.x, 0.0, rg_wind.y) * d;
		move.y -= d * d / (2.0 * max(y, 1.0));
	}
	// Souffle des voitures (contrat-souffle.md) : pieds à moins de 60 m de la caméra.
	if (wake_on && rg_wake_count > 0 && length(INV_VIEW_MATRIX[3].xyz - foot) < 60.0)
		move += rgw_wake(foot, rgw_wake_weight(y), TIME);
	VERTEX += inverse(mat3(MODEL_MATRIX)) * move;
}

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 base = texture(albedo_tex, uv) * albedo_color;
	if (use_vertex_color) base *= COLOR;
	base.rgb = max(color_tone * base.rgb, vec3(0.0));
	vec3 normal = NORMAL;

	if (use_normal) {
		// Repère tangent déduit des dérivées d'écran : le GLB n'a pas de tangentes.
		vec3 sampled = texture(normal_tex, uv).xyz * 2.0 - 1.0;
		sampled.xy *= normal_scale;
		vec3 dp1 = dFdx(VERTEX);
		vec3 dp2 = dFdy(VERTEX);
		vec2 duv1 = dFdx(uv);
		vec2 duv2 = dFdy(uv);
		vec3 n = normalize(NORMAL);
		vec3 dp2perp = cross(dp2, n);
		vec3 dp1perp = cross(n, dp1);
		vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
		vec3 b = dp2perp * duv1.y + dp1perp * duv2.y;
		float scale = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
		normal = normalize(mat3(t * scale, b * scale, n) * normalize(sampled));
	}

	ALBEDO = base.rgb;
	ALPHA = base.a;
	ALPHA_HASH_SCALE = 1.0;
	NORMAL = normal;
	ROUGHNESS = roughness_value;
	METALLIC = metallic_value;
	SPECULAR = specular_value;
	BACKLIGHT = base.rgb * backlight_scale;
}
