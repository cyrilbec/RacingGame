shader_type canvas_item;
render_mode blend_disabled;

// One step of the water film on the body UV space (v = 0 front, v = 1 rear, u = 0 left). R = thickness 0-1.
uniform sampler2D prev_film : filter_linear, repeat_disable;
uniform vec2 accel_mps2 = vec2(0.0);
uniform float dt = 0.0166;
uniform float wet = 0.0;
uniform float rain_gain = 0.25;
uniform float flow_gain = 0.6;
uniform float merge_gain = 0.15;
uniform bool clear_film = false;

const float EPSILON = 0.0008;

void fragment() {
	if (clear_film) {
		COLOR = vec4(0.0);
	} else {
		vec2 texel = 1.0 / vec2(textureSize(prev_film, 0));
		// Gravity and inertia: film moves toward decreasing v and with the acceleration.
		vec2 d = flow_gain * dt * (-accel_mps2 * vec2(1.0, -1.0));
		vec2 p = UV - d;
		float film = texture(prev_film, p).r;
		float avg = 0.25 * (texture(prev_film, p + vec2(texel.x, 0.0)).r + texture(prev_film, p - vec2(texel.x, 0.0)).r
			+ texture(prev_film, p + vec2(0.0, texel.y)).r + texture(prev_film, p - vec2(0.0, texel.y)).r);
		film = mix(film, avg, clamp(merge_gain, 0.0, 1.0));
		if (film < EPSILON) {
			film *= pow(0.97, dt);
		}
		film += wet * rain_gain * dt;
		COLOR = vec4(clamp(film, 0.0, 1.0), 0.0, 0.0, 1.0);
	}
}
