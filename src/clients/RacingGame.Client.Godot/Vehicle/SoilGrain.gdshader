shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_lambert_wrap, specular_disabled, world_vertex_coords;

// Projections de sol (VehicleTireEmissions). Grain fin dessiné comme une courte traînée face caméra, orientée selon sa vitesse (align_y du process).
// Sous le pixel, la traînée est élargie à un pixel et son opacité réduite d'autant : la couverture est
// conservée, les milliers de grains forment un voile au lieu de scintiller ou de disparaître.

uniform float base_width = 0.0016;     // m, largeur d'un grain à l'échelle 1
uniform float streak_length = 0.03;    // m, longueur de traînée à l'échelle 1
uniform float opacity_gain = 1.0;
uniform sampler2D speckle : filter_linear_mipmap;   // nappe : amas de grains (alpha), sinon profil analytique
uniform bool use_speckle = false;

varying float coverage;

void vertex() {
	vec3 center = MODEL_MATRIX[3].xyz;
	vec3 axis = MODEL_MATRIX[1].xyz;
	float sc = max(length(axis), 1e-5);
	vec3 d = axis / sc;
	float w = base_width * sc;
	float len = streak_length * sc;
	vec3 to_cam = CAMERA_POSITION_WORLD - center;
	float dist = max(length(to_cam), 1e-3);
	to_cam /= dist;
	float px = 2.0 * dist / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	vec3 side = cross(d, to_cam);
	float sl = length(side);
	side = sl > 1e-4 ? side / sl : vec3(1.0, 0.0, 0.0);
	float wd = max(w, px);
	float ld = max(len, px);
	coverage = (w * len) / (wd * ld);
	VERTEX = center + side * VERTEX.x * wd + d * VERTEX.y * ld;
	NORMAL = normalize(to_cam * 0.5 + vec3(0.0, 0.8, 0.0));
}

void fragment() {
	float across = UV.x * 2.0 - 1.0;
	float along = UV.y * 2.0 - 1.0;
	float profile = (1.0 - across * across) * (1.0 - along * along * along * along);
	if (use_speckle) profile = texture(speckle, UV).a;
	ALBEDO = COLOR.rgb;
	ALPHA = clamp(COLOR.a * coverage * opacity_gain * profile * 1.6, 0.0, 1.0);
}
