shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Track/RoadState.gdshaderinc"
#include "res://Track/AsphaltDetail.gdshaderinc"
#include "res://Track/KerbDetail.gdshaderinc"

// Matériau opaque de route ou de vibreur : reprend le StandardMaterial3D du GLB, puis applique l'état de route
// (gomme, billes, débris, eau) là où UV2 porte les coordonnées (station, décalage) cuites par tools/content/bake-road-uv.ps1.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform mat3 color_tone = mat3(1.0);   // matrice de couleur du calque RoadTone (contrat), identité par défaut
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_scale : hint_range(-16.0, 16.0) = 1.0;
uniform bool use_normal = false;
uniform sampler2D roughness_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool use_roughness_tex = false;
uniform float roughness_value : hint_range(0.0, 1.0) = 1.0;
uniform float metallic_value : hint_range(0.0, 1.0) = 0.0;
uniform float road_kind = 0.0;   // 0 route, 1 vibreur
global uniform float rg_offroad_wetness;

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 base = texture(albedo_tex, uv) * albedo_color;
	base.rgb = max(color_tone * base.rgb, vec3(0.0));
	vec3 albedo = base.rgb;
	float roughness = roughness_value;
	if (use_roughness_tex) roughness *= texture(roughness_tex, uv).g;
	float specular = 0.5;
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

	if (road_valid(UV2)) {
		vec2 so = vec2(mod(UV2.x, rg_road_grid.w), UV2.y);
		if (!road_debug_apply(so, road_kind, albedo, roughness, specular)) {
			vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
			vec3 detail_ts = vec3(0.0, 0.0, 1.0);
			asphalt_detail(world_pos, base.rgb, albedo, roughness, detail_ts, road_kind);
			normal = asphalt_perturb(normal, VERTEX, world_pos.xz, detail_ts);
			if (road_kind > 0.5) kerb_detail(so, VERTEX, albedo, roughness, normal);
			road_state_apply_kind(so, world_pos, TIME, albedo, roughness, specular, normal, VIEW_MATRIX, road_kind);
			paved_wet_film(rg_offroad_wetness * road_water_uncovered(so), albedo, roughness);
		}
	} else {
		paved_wet_film(rg_offroad_wetness, albedo, roughness);
	}

	ALBEDO = albedo;
	ROUGHNESS = roughness;
	SPECULAR = specular;
	METALLIC = metallic_value;
	NORMAL = normal;
}
