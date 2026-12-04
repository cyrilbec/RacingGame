shader_type spatial;
render_mode blend_mix, depth_prepass_alpha, cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "res://Track/RoadState.gdshaderinc"

// Décalque transparent de route (bords, dégagements, joints, lignes, traces du GLB) : reprend le StandardMaterial3D
// (alpha à prépasse de profondeur, deux faces) et reçoit l'eau comme la route qu'il recouvre (carte d'eau, ou hors
// carte le film paved_wet_film), sans gomme ni détail d'asphalte qui changeraient son dessin. Sinon il reste sec dessus.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform float roughness_value : hint_range(0.0, 1.0) = 1.0;
uniform float metallic_value : hint_range(0.0, 1.0) = 0.0;
uniform float road_kind = 0.0;   // 0 route, 1 vibreur
global uniform float rg_offroad_wetness;

void fragment() {
	vec4 base = texture(albedo_tex, UV * uv1_scale.xy + uv1_offset.xy) * albedo_color;
	vec3 albedo = base.rgb;
	float roughness = roughness_value;
	float specular = 0.5;
	vec3 normal = NORMAL;

	if (road_valid(UV2)) {
		vec2 so = vec2(mod(UV2.x, rg_road_grid.w), UV2.y);
		if (!road_debug_apply(so, road_kind, albedo, roughness, specular)) {
			vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
			road_water_apply(so, world_pos, TIME, albedo, roughness, specular, normal, VIEW_MATRIX, road_kind);
			paved_wet_film(rg_offroad_wetness * road_water_uncovered(so), albedo, roughness);
		}
	} else {
		paved_wet_film(rg_offroad_wetness, albedo, roughness);
	}

	ALBEDO = albedo;
	ALPHA = base.a;
	ROUGHNESS = roughness;
	SPECULAR = specular;
	METALLIC = metallic_value;
	NORMAL = normal;
}
