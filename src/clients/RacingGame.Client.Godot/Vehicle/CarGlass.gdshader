shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back;

// Car glass and lamp lenses: tinted by the source albedo, more opaque and reflective at grazing angle,
// dirt and rain droplets from the shared surface functions. `lens` = 1 for the lamp lenses (alpha x 0.6, never dirty).

#include "res://Vehicle/CarSurfaceCommon.gdshaderinc"

uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_tex : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform float lens = 0.0;
// Night: lit lens (host lamp flags), energy already scaled by EmissiveScale. 0 = off, nothing changes in daytime.
uniform vec3 lens_emission : source_color = vec3(0.0);
uniform float lens_energy = 0.0;

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 col = albedo_color * texture(albedo_tex, uv);
	vec3 nrm = normalize(NORMAL);
	float ndotv = clamp(dot(nrm, VIEW), 0.0, 1.0);
	float a = mix(col.a, 0.95, pow(1.0 - ndotv, 5.0));
	vec3 albedo = col.rgb;
	float r = 0.02;

	if (lens > 0.5) {
		a *= 0.6;
		if (lens_energy > 0.0) {
			a = max(a, 0.9);
			EMISSION = lens_emission * lens_energy;
		}
	} else {
		vec3 pos = v_car_pos;
		vec3 cn = v_car_nrm;
		float grain = valeur_bruit3(pos * 6.0).x * 0.6 + valeur_bruit3(pos * 25.0).x * 0.4;
		float dirt = surface_dirt(pos, cn, grain);
		if (dirt > 0.0) {
			vec3 dirt_color = mix(vec3(0.42, 0.38, 0.32), vec3(0.18, 0.15, 0.11), wet);
			albedo = mix(albedo, dirt_color, dirt * 0.6);
			a = max(a, dirt * 0.55);
			r = mix(r, 0.6, dirt);
		}
		if (wet > 0.0) {
			float drop_fade;
			vec3 drop = drop_offset(pos, cn, 1.0 - dirt, mat3(VIEW_MATRIX) * transpose(mat3(car_world_to_local)), drop_fade);
			nrm = normalize(nrm + drop);
			r = mix(r, 0.05, drop_fade);
			a = max(a, drop_fade * 0.5);
		}
	}
	NORMAL = nrm;
	ALBEDO = albedo;
	ROUGHNESS = r;
	SPECULAR = 0.5;
	ALPHA = clamp(a, 0.0, 1.0);
}
