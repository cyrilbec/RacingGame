shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded, shadows_disabled;

// Water on the windscreen, drawn as the material overlay of the glass mesh (WindscreenRain.cs). The coverage of each sector of each
// blade comes from WindscreenWater (uniform array), the rest of the glass from `unswept`. Drops are procedural: they refract the
// screen, slide slowly along the flow, and a light film blurs the scene where the glass is wet.

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform mat4 model_from_mesh = mat4(1.0);
// Two rows per blade (x and z of the blade frame, translation in w): q = rows . (model position, 1).
uniform vec4 blade_rows[8];
uniform float blade_radius[4];
uniform int blade_count = 0;
uniform int sectors = 32;
uniform float coverage[128];
uniform float sweep_min = 0.0;
uniform float sweep_max = 1.0;
uniform float unswept = 0.0;
uniform float flow = -1.0;
uniform float time_s = 0.0;
uniform vec3 slope_dir = vec3(0.0, 0.6, 0.8);
uniform float film_blur = 2.5;

varying vec3 model_pos;

void vertex() {
	model_pos = (model_from_mesh * vec4(VERTEX, 1.0)).xyz;
}

float hash11(float n) {
	return fract(sin(n * 127.1) * 43758.5453);
}

vec2 hash22(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.xx + q.yz) * q.zy);
}

float local_coverage(vec3 p) {
	for (int i = 0; i < 4; i++) {
		if (i >= blade_count) {
			break;
		}
		vec4 rx = blade_rows[2 * i];
		vec4 rz = blade_rows[2 * i + 1];
		float qx = dot(rx.xyz, p) + rx.w;
		float qz = dot(rz.xyz, p) + rz.w;
		float r = length(vec2(qx, qz));
		float theta = atan(qx, qz);
		if (theta >= sweep_min && theta <= sweep_max && r <= blade_radius[i] * 1.15) {
			float span = max(sweep_max - sweep_min, 1e-4);
			int s = clamp(int(floor((theta - sweep_min) / span * float(sectors))), 0, sectors - 1);
			return coverage[i * sectors + s];
		}
	}
	return unswept;
}

// x: drop mask, yz: offset of the refracted image (unit disc).
vec3 drop_layer(vec2 uv, float cell, float cov, float slide) {
	vec2 g = uv / cell;
	vec2 id = floor(g);
	vec2 f = fract(g) - 0.5;
	vec2 h = hash22(id);
	float exists = step(h.x, cov);
	float t = fract(time_s * slide * (0.4 + h.y) + h.x * 7.0);
	vec2 c = vec2((h.y - 0.5) * 0.4, -flow * (0.5 - t) * 0.5);
	float fade = smoothstep(0.0, 0.12, t) * smoothstep(1.0, 0.88, t);
	float size = 0.16 + 0.22 * hash11(h.x * 91.7 + h.y);
	vec2 d = (f - c) / size;
	float m = smoothstep(1.0, 0.7, length(d)) * exists * fade;
	return vec3(m, d * m);
}

void fragment() {
	float cov = local_coverage(model_pos);
	if (cov < 0.003) {
		discard;
	}
	vec2 g = vec2(model_pos.x, dot(model_pos, slope_dir));
	vec3 big = drop_layer(g, 0.05, cov * 0.8, 0.02);
	vec3 small = drop_layer(g + vec2(13.7, 4.1), 0.02, cov, 0.0);
	float mask = clamp(big.x + small.x, 0.0, 1.0);
	vec2 refraction = -(big.yz * 0.06 + small.yz * 0.025);
	vec3 sharp = textureLod(screen_tex, SCREEN_UV + refraction, 0.0).rgb;
	vec3 blurred = textureLod(screen_tex, SCREEN_UV, film_blur * cov).rgb;
	float edge = clamp(length(big.yz) + length(small.yz), 0.0, 1.0);
	vec3 drop_color = sharp * (1.0 - 0.25 * edge * edge);
	ALBEDO = mix(blurred, drop_color, mask);
	ALPHA = clamp(max(mask, cov * 0.55), 0.0, 1.0);
}
