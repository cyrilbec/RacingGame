shader_type spatial;
render_mode cull_disabled, shadows_disabled;

// Rotation blur disc of a rim (plan 36, prompt 06): lit metal in the average colour of the rim, radial streaks, drawn over the rim
// face with an alpha hash equal to the blur weight. The disc axis is its local Y.

uniform float blur : hint_range(0.0, 1.0) = 0.0;
uniform vec3 tint : source_color = vec3(0.5);

float streak(float x) {
	float i = floor(x);
	float f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	float a = fract(sin(i * 12.9898) * 43758.5453);
	float b = fract(sin((i + 1.0) * 12.9898) * 43758.5453);
	return mix(a, b, f);
}

varying vec3 v_local;

void vertex() {
	v_local = VERTEX;
}

void fragment() {
	float angle = atan(v_local.z, v_local.x);
	float n = streak(angle * 40.0) * 0.6 + streak(angle * 150.0) * 0.4;
	ALBEDO = tint * (0.75 + 0.5 * n);
	METALLIC = 0.8;
	ROUGHNESS = 0.35;
	ALPHA = blur;
	ALPHA_HASH_SCALE = 1.0;
}
