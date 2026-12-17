// Shared by CarSurface and CarGlass: car frame, surface state uniforms, noise, dirt and rain droplets.
// Car frame: model positions and normals (X right, Y up, Z back), in metres.

// World-to-car transform (affine), as three rows: a vec4 uniform costs no managed allocation on the C# side, a mat4 does.
uniform vec4 car_world_to_local_row0 = vec4(1.0, 0.0, 0.0, 0.0);
uniform vec4 car_world_to_local_row1 = vec4(0.0, 1.0, 0.0, 0.0);
uniform vec4 car_world_to_local_row2 = vec4(0.0, 0.0, 1.0, 0.0);
#define car_world_to_local transpose(mat4(car_world_to_local_row0, car_world_to_local_row1, car_world_to_local_row2, vec4(0.0, 0.0, 0.0, 1.0)))
uniform float ground_y = 0.0;
uniform vec3 wheel_center[4];
uniform float wheel_radius = 0.0;
uniform float dirt_spray = 0.0;
uniform float dirt_front = 0.0;
uniform float dirt_top = 0.0;
uniform float bugs = 0.0;
uniform float rubber_specks = 0.0;
uniform float wet = 0.0;
uniform float speed_mps = 0.0;
uniform sampler2D water_film : filter_linear, repeat_disable;
uniform bool water_film_active = false;

varying vec3 v_car_pos;
varying vec3 v_car_nrm;

vec3 hash33(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.xxy + p.yxx) * p.zyx);
}

// Trilinear value noise in [0, 1]^3 (one value per component).
vec3 valeur_bruit3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec3 n000 = hash33(i);
	vec3 n100 = hash33(i + vec3(1.0, 0.0, 0.0));
	vec3 n010 = hash33(i + vec3(0.0, 1.0, 0.0));
	vec3 n110 = hash33(i + vec3(1.0, 1.0, 0.0));
	vec3 n001 = hash33(i + vec3(0.0, 0.0, 1.0));
	vec3 n101 = hash33(i + vec3(1.0, 0.0, 1.0));
	vec3 n011 = hash33(i + vec3(0.0, 1.0, 1.0));
	vec3 n111 = hash33(i + vec3(1.0, 1.0, 1.0));
	return mix(mix(mix(n000, n100, f.x), mix(n010, n110, f.x), f.y),
			mix(mix(n001, n101, f.x), mix(n011, n111, f.x), f.y), f.z);
}

void vertex() {
	mat4 to_car = car_world_to_local * MODEL_MATRIX;
	v_car_pos = (to_car * vec4(VERTEX, 1.0)).xyz;
	v_car_nrm = normalize((to_car * vec4(NORMAL, 0.0)).xyz);
}

// Dirt coverage in [0, 1] (spray from the wheels and the ground, front splatter, dust on top); 0 on a clean car.
float surface_dirt(vec3 pos, vec3 cn, float grain) {
	if (dirt_spray + dirt_front + dirt_top <= 0.0) return 0.0;
	float e_low = 1.0 - smoothstep(0.15, 0.55, pos.y - ground_y);
	float e_wheel = 0.0;
	for (int i = 0; i < 4; i++) {
		vec3 q = pos - wheel_center[i];
		float ex = q.x / 0.45;
		e_wheel = max(e_wheel, exp(-ex * ex) * smoothstep(-0.1, 0.3, q.z) * exp(-max(q.z, 0.0) / 1.2) * (1.0 - smoothstep(0.1, 0.6, q.y)));
	}
	float e_spray = max(e_low * 0.7, e_wheel);
	float e_front = smoothstep(0.3, 0.9, -cn.z);
	float e_top = smoothstep(0.5, 0.9, cn.y);
	float k = 0.35 + 0.65 * grain;
	return max(max(smoothstep(1.0 - dirt_spray, 1.25 - dirt_spray, e_spray * k),
			smoothstep(1.0 - dirt_front, 1.25 - dirt_front, e_front * k) * 0.7),
			smoothstep(1.0 - dirt_top, 1.25 - dirt_top, e_top * k));
}

// Bugs and rubber specks on front-facing surfaces. One random spot per cell of the car frame
// (12 mm cells for bugs, spots of 2 to 6 mm; 6 mm cells for rubber, spots of 1 to 3 mm), faded out when a pixel covers several cells.
// `bug` and `rubber` are coverage in [0, 1]; `bug_tone` goes from light ochre (0) to brown (1). All zero on a clean car.
void front_specks(vec3 pos, vec3 cn, out float bug, out float rubber, out float bug_tone) {
	bug = 0.0;
	rubber = 0.0;
	bug_tone = 0.0;
	float mask = smoothstep(0.2, 0.7, -cn.z);
	if (mask <= 0.0 || bugs + rubber_specks <= 0.0) return;
	if (bugs > 0.0) {
		vec3 cell_p = pos * 83.0;
		vec3 cell = floor(cell_p);
		vec3 hh = hash33(cell);
		vec3 h2 = hash33(cell + 17.0);
		float present = step(hh.x, bugs * mask * 0.12);
		vec3 d = cell_p - (cell + 0.25 + 0.5 * hh.yzx);
		d -= cn * dot(d, cn);
		float radius = mix(0.12, 0.25, h2.x);
		float fade = 1.0 - smoothstep(0.4, 1.0, length(fwidth(cell_p)));
		bug = present * fade * (1.0 - smoothstep(radius * 0.7, radius, length(d)));
		bug_tone = h2.y;
	}
	if (rubber_specks > 0.0) {
		vec3 cell_p = pos * 166.0;
		vec3 cell = floor(cell_p);
		vec3 hh = hash33(cell + 41.0);
		vec3 h2 = hash33(cell + 59.0);
		float low = 1.0 - 0.6 * smoothstep(0.4, 0.6, pos.y - ground_y);
		float present = step(hh.x, rubber_specks * mask * low * 0.15);
		vec3 d = cell_p - (cell + 0.25 + 0.5 * hh.yzx);
		d -= cn * dot(d, cn);
		float radius = mix(0.08, 0.25, h2.x);
		float fade = 1.0 - smoothstep(0.4, 1.0, length(fwidth(cell_p)));
		rubber = present * fade * (1.0 - smoothstep(radius * 0.7, radius, length(d)));
	}
}

// Rain droplets: one random dome per cell of the car frame, gone once the car goes fast. Returns the normal offset in view space
// (to add to the normal) and the droplet weight in `fade`; zero on a surface that does not face up.
vec3 drop_offset(vec3 pos, vec3 cn, float free_dirt, mat3 car_to_view, out float fade) {
	fade = 0.0;
	if (cn.y <= 0.2) return vec3(0.0);
	if (water_film_active) {
		// Player car: droplets read from the water film (R = thickness); UV: u = 0 left, v = 0 front (car Z points back).
		vec3 centre = 0.25 * (wheel_center[0] + wheel_center[1] + wheel_center[2] + wheel_center[3]);
		vec2 uv = vec2(0.5 + (pos.x - centre.x) / 2.1, 0.5 + (pos.z - centre.z) / 4.8);
		vec2 px = 1.0 / vec2(textureSize(water_film, 0));
		float h_l = texture(water_film, uv - vec2(px.x, 0.0)).r;
		float h_r = texture(water_film, uv + vec2(px.x, 0.0)).r;
		float h_f = texture(water_film, uv - vec2(0.0, px.y)).r;
		float h_b = texture(water_film, uv + vec2(0.0, px.y)).r;
		float h = texture(water_film, uv).r;
		float present_f = smoothstep(0.02, 0.15, h) * step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
		fade = (1.0 - smoothstep(0.4, 1.0, length(fwidth(pos * 60.0)))) * present_f * free_dirt;
		if (fade <= 0.0) return vec3(0.0);
		// Gradient of the thickness gives the slope of the film in the car frame (X right, Z back).
		vec3 g = vec3(h_l - h_r, 0.0, h_f - h_b) * 6.0;
		g -= cn * dot(g, cn);
		g *= min(1.0, 0.6 / max(length(g), 1e-4));
		return fade * (car_to_view * g);
	}
	vec3 cell_p = pos * 60.0;
	vec3 cell = floor(cell_p);
	vec3 hh = hash33(cell);
	float present = step(hh.x, wet * 0.6 * (1.0 - smoothstep(5.0, 15.0, speed_mps)));
	vec3 d = cell_p - (cell + 0.2 + 0.6 * hh.yzx);
	d -= cn * dot(d, cn);
	float dist = length(d);
	fade = (1.0 - smoothstep(0.4, 1.0, length(fwidth(cell_p)))) * present * (1.0 - smoothstep(0.25, 0.35, dist)) * free_dirt;
	if (fade <= 0.0) return vec3(0.0);
	vec3 g = d / sqrt(max(0.1225 - dist * dist, 0.0025)) * 0.6;
	g *= min(1.0, 1.2 / max(length(g), 1e-4));
	return fade * (car_to_view * g);
}
