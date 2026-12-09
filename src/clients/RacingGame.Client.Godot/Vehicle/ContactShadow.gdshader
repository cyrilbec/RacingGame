shader_type spatial;
render_mode blend_mul, unshaded, depth_draw_never, cull_disabled, fog_disabled, shadows_disabled;

// Ombre de contact sous la voiture : multiplie la route par (1 - masque). Noir, jamais plus clair que la route
// (remplace le Decal, qui éclaircissait un rectangle).
uniform sampler2D mask : filter_linear, repeat_disable;
uniform float bias = 0.0004;

void vertex() {
	POSITION.z += bias * POSITION.w;   // vers la caméra (profondeur inversée) : évite le z-fighting avec la route
}

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = texture(mask, UV).a;
}
