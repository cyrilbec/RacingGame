// Corps commun de TrackSurface.gdshader (une face) et TrackSurfaceTwoSided.gdshader (double face, comme le GLB d'Imola).
// Matériau opaque hors route (béton, métal, pneus) : reprend le StandardMaterial3D du GLB, puis ajoute le détail biplanaire
// de la famille et la réaction à la pluie.

#define SURFACE_FAMILY
#include "res://Track/SurfaceDetail.gdshaderinc"

global uniform float rg_offroad_wetness;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_scale : hint_range(-16.0, 16.0) = 1.0;
uniform bool use_normal = false;
uniform float metallic_value : hint_range(0.0, 1.0) = 0.0;
uniform float specular_value : hint_range(0.0, 1.0) = 0.5;

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 base = texture(albedo_tex, uv) * albedo_color;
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

	vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 world_normal = normalize((INV_VIEW_MATRIX * vec4(normal, 0.0)).xyz);
	vec3 albedo;
	float roughness;
	vec3 detail_normal;
	surface_family_detail(world_pos, world_normal, base.rgb, rg_offroad_wetness, albedo, roughness, detail_normal);

	ALBEDO = albedo;
	ROUGHNESS = roughness;
	SPECULAR = specular_value;
	METALLIC = metallic_value;
	// Toile : transparence au soleil légère (lumière transmise par la face opposée).
	if (family == 5) BACKLIGHT = albedo * 0.3;
	NORMAL = normalize((VIEW_MATRIX * vec4(detail_normal, 0.0)).xyz);
}
