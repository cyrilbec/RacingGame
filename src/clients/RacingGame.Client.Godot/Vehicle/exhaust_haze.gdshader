shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;

// Air chaud (plan 85) : quad billboard d'axe vertical qui deforme l'image derriere l'echappement.
// strength = k (0 a 1) ; bruit de valeur anime : frequence 18 par metre, montee 1.2 m/s, amplitude 0.004 * k en UV d'ecran.
uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear;
uniform float strength = 0.0;
uniform float amplitude = 0.004;
uniform float frequency = 18.0;
uniform float rise_speed = 1.2;
uniform float edge_smooth = 0.15;

varying vec3 world_pos;

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float vnoise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec3 right = normalize(cross(up, INV_VIEW_MATRIX[2].xyz));
	vec3 facing = normalize(cross(right, up));
	world_pos = origin + right * VERTEX.x + up * VERTEX.y;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right, 0.0), vec4(up, 0.0), vec4(facing, 0.0), vec4(origin, 1.0));
}

void fragment() {
	vec3 p = world_pos * frequency - vec3(0.0, rise_speed * frequency * TIME, 0.0);
	vec2 n = vec2(vnoise(p), vnoise(p + vec3(37.1, 11.7, 5.3))) * 2.0 - 1.0;
	vec2 e = min(UV, vec2(1.0) - UV);
	float fade = smoothstep(0.0, edge_smooth, e.x) * smoothstep(0.0, edge_smooth, e.y);
	vec2 uv = SCREEN_UV + n * amplitude * strength * fade;
	ALBEDO = texture(screen_tex, uv).rgb;
	ALPHA = fade;
}
