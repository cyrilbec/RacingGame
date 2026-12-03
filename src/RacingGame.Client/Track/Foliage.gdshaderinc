// Corps commun de Foliage.gdshader (une face) et FoliageTwoSided.gdshader (double face, comme les plans d'arbres des GLB).
// Arbres en plans d'AC (plan 37, prompt 19) : reprend le BaseMaterial3D du GLB (albedo, couleur, UV, normale, rugosité),
// alpha haché, lumière traversante (BACKLIGHT) et mouvement au vent : frémissement le long de la normale, balancement
// dans la direction du vent (celui des nuages), pondéré par l'ancrage.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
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
uniform vec2 wind_dir = vec2(0.707, -0.707);
uniform float shiver_amp = 0.02;
uniform float sway_amp = 0.08;
// 0 : frémissement seul ; 1 : balancement pondéré par 1 - UV.y (bas de la texture = pied de l'arbre).
uniform int anchor_mode = 0;

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

// Bruit de valeur lissé, dans [-1, 1].
float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float v = mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), u.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), u.x), u.y);
	return v * 2.0 - 1.0;
}

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Frémissement : 0,02 m le long de la normale (repère objet).
	VERTEX += NORMAL * shiver_amp * value_noise(world.xz * 0.7 + vec2(TIME * 2.3));
	// Balancement : 0,08 m vers le vent, phase commune à une maille de 6 m.
	float anchor = anchor_mode == 1 ? 1.0 - UV.y : 0.0;
	if (anchor > 0.0) {
		float phase = hash12(floor(world.xz / 6.0)) * TAU;
		vec3 sway = vec3(wind_dir.x, 0.0, wind_dir.y) * sway_amp * anchor * sin(TIME * 1.1 + phase);
		VERTEX += inverse(mat3(MODEL_MATRIX)) * sway;
	}
}

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 base = texture(albedo_tex, uv) * albedo_color;
	if (use_vertex_color) base *= COLOR;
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
