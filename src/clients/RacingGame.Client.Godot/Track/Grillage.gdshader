shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

// Grillages, fils et barreaux (famille « grillage » de materials_look.json). Reprend le BaseMaterial3D du GLB.
// Les mipmaps moyennent l'alpha d'une maille fine : de loin elle disparaîtrait ou deviendrait grise. L'alpha est regonflé
// selon le niveau de mipmap (même principe que alpha_mip_scale de Vegetation.gdshader) puis resserré à un pixel autour
// du seuil ; haché, il lisse les bords au TAA et ajoure l'ombre. Anisotropie pour les vues rasantes.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform bool use_vertex_color = false;
uniform bool use_alpha = true;
uniform float alpha_mip_scale = 0.35;
uniform float roughness_value : hint_range(0.0, 1.0) = 0.6;
uniform float metallic_value : hint_range(0.0, 1.0) = 0.0;
uniform float specular_value : hint_range(0.0, 1.0) = 0.5;

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 base = texture(albedo_tex, uv) * albedo_color;
	if (use_vertex_color) base *= COLOR;
	ALBEDO = base.rgb;
	if (use_alpha) {
		vec2 texel = uv * vec2(textureSize(albedo_tex, 0));
		vec2 tx = dFdx(texel);
		vec2 ty = dFdy(texel);
		float lod = max(0.0, 0.5 * log2(max(dot(tx, tx), dot(ty, ty))));
		float a = base.a * (1.0 + lod * alpha_mip_scale);
		ALPHA = clamp((a - 0.5) / max(fwidth(a), 1e-4) + 0.5, 0.0, 1.0);
		ALPHA_HASH_SCALE = 1.0;
	}
	ROUGHNESS = roughness_value;
	METALLIC = metallic_value;
	SPECULAR = specular_value;
}
