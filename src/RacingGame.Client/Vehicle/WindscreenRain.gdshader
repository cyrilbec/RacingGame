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
uniform vec2 big_offset;
uniform vec2 small_offset;
uniform vec2 big_velocity;
uniform vec2 small_velocity;
uniform float renew_phase;
uniform float blade_angle[4];
uniform float blade_dir[4];
uniform float blade_load[4];
uniform float edge_water[8];
uniform float since_wipe[128];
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

// Single loop over the blades. bi: blade whose disc holds the pixel (-1 if none); sec: sector in the sweep (-1 outside, deposit zone).
// A pixel ahead of the blade takes the coverage of the neighbouring sector (sharp wiping edge).
float local_coverage(vec3 p, out int bi, out int sec, out float theta, out float r) {
	bi = -1;
	sec = -1;
	theta = 0.0;
	r = 0.0;
	for (int i = 0; i < 4; i++) {
		if (i >= blade_count) {
			break;
		}
		vec4 rx = blade_rows[2 * i];
		vec4 rz = blade_rows[2 * i + 1];
		float qx = dot(rx.xyz, p) + rx.w;
		float qz = dot(rz.xyz, p) + rz.w;
		r = length(vec2(qx, qz));
		theta = atan(qx, qz);
		if (r <= blade_radius[i] * 1.15 && theta >= sweep_min - 0.06 && theta <= sweep_max + 0.06) {
			bi = i;
			if (theta >= sweep_min && theta <= sweep_max) {
				float span = max(sweep_max - sweep_min, 1e-4);
				int s = clamp(int(floor((theta - sweep_min) / span * float(sectors))), 0, sectors - 1);
				sec = s;
				float c = coverage[i * sectors + s];
				if ((theta - blade_angle[i]) * blade_dir[i] > 0.0) {
					int sn = clamp(s + int(blade_dir[i]), 0, sectors - 1);
					c = coverage[i * sectors + sn];
				}
				return c;
			}
			return unswept;
		}
	}
	return unswept;
}

// Slowly varying wetness (0 to 1, mean 0.5) from two crossed sines: wetter and drier patches, so the drops never look like a grid.
float wet_zone(vec2 p) {
	return 0.5 + 0.25 * sin(p.x + 1.7 * sin(p.y * 0.8 + 1.3)) + 0.25 * sin(p.y * 1.1 + 1.3 * sin(p.x * 0.6 + 2.0));
}

// x: drop mask, yz: offset of the refracted image (unit disc). The layer is already shifted by its glass offset.
// Metaball field over the 3x3 neighbouring cells: each drop adds (1 / distance in radii)^k, the mask is a smoothed threshold on the sum,
// so an isolated drop keeps its radius while close drops bridge and merge into a larger one. k = 2 to 5 per drop ("sticky" drops merge
// from further away, others stay apart): coalescence is probabilistic. Radius = size_scale * clamp(0.19 * exp(0.42 z), 0.15, 0.38), z ~ N(0,1)
// (sum of three hashes), i.e. lognormal with a tail toward the big drops: big (14 mm cells x 0.8) 1.7 to 4.3 mm, small (6 mm x 0.65) 0.6 to 1.5 mm.
// The drop density is modulated by wet_zone (zone_freq: radians per cell).
vec3 drop_layer(vec2 g, float size_scale, float cov, vec2 vel, bool small_layer, float zone_freq) {
	vec2 id = floor(g);
	vec2 fp = fract(g) - 0.5;
	// vel is in m/s on the glass (0 to MaxDropSpeedMps = 2). Above the pinning the drop becomes a streak: a head (radius rad) and a
	// tapered tail behind it, the whole capsule kept inside its cell (head pushed forward when the tail needs room).
	float speed = length(vel);
	vec2 dir = speed > 1e-5 ? vel / speed : vec2(0.0, 1.0);
	float k_speed = speed > 1e-5 ? 1.0 - exp(-speed / 0.8) : 0.0;
	vec2 ad = max(abs(dir), vec2(1e-4));
	vec2 sg = sign(dir);
	vec2 zone_seed = small_layer ? vec2(31.0, 17.0) : vec2(0.0);
	float field = 0.0;
	float wsum = 0.0;
	vec2 offs = vec2(0.0);
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 o = vec2(float(i), float(j));
			vec2 cid = id + o;
			vec2 h = hash22(cid);
			float zone = wet_zone(cid * zone_freq + zone_seed);
			if (h.x >= clamp(cov * (0.35 + 1.3 * zone), 0.0, 1.0)) {
				continue;
			}
			vec2 h2 = hash22(cid + 57.3);
			float t = small_layer ? fract(renew_phase * 1.7 + h.x * 7.0) : fract(renew_phase * (0.4 + h.y) + h.x * 7.0);
			float fade = smoothstep(0.0, 0.12, t) * smoothstep(1.0, 0.88, t);
			float z = (h2.x + h2.y + hash11(h.x * 91.7 + h.y) - 1.5) * 2.0;
			float size = size_scale * clamp(0.19 * exp(0.42 * z), 0.15, 0.38);
			vec2 c = (h - 0.5) * 0.4;
			vec2 head = c;
			float len = 0.0;
			float rad = size;
			if (speed > 1e-5) {
				rad = size * mix(1.0, 0.7, k_speed);
				vec2 hb = (vec2(0.42 - rad) - sg * c) / ad;
				vec2 tb = (vec2(0.42 - 0.3 * rad) + sg * c) / ad;
				float room_head = max(min(hb.x, hb.y), 0.0);
				float room_tail = max(min(tb.x, tb.y), 0.0);
				len = min(0.95 * k_speed, room_head + room_tail);
				head = c + dir * clamp(len - room_tail, 0.0, room_head);
			}
			vec2 q = fp - o - head;
			float along = dot(q, dir);
			float taper = len > 1e-4 ? clamp(-along / len, 0.0, 1.0) : 0.0;
			vec2 d = (q - dir * clamp(along, -len, 0.0)) / (rad * mix(1.0, 0.3, taper));
			// Window: cells outside the 3x3 are at least 1.35 cells away, so the field fades to 0 before it would be cut.
			float win = smoothstep(1.3, 0.9, length(q));
			float k = 2.0 + 3.0 * hash11(h.y * 53.1 + h.x * 3.7);
			float fi = fade * win * exp(-k * log(max(length(d), 1e-3)));
			float w = min(fi, 1.0);
			field += fi;
			wsum += w;
			offs += d * w;
		}
	}
	float m = smoothstep(0.7, 1.3, field);
	return vec3(m, offs / max(wsum, 1.0) * m);
}

void fragment() {
	int bi;
	int sec;
	float theta;
	float r;
	float cov = local_coverage(model_pos, bi, sec, theta, r);

	// Bead pushed by the blade, deposit at the ends of the sweep and streaks behind the blade.
	float bead = 0.0;
	float trace = 0.0;
	float deposit = 0.0;
	float cut = 1.0;
	float bead_u = 0.0;
	// Arc length ahead of the blade (m) and its screen gradient (outside the branch: derivatives), the direction the bead is lensed in.
	int bs = max(bi, 0);
	float a_raw = (theta - blade_angle[bs]) * blade_dir[bs] * r;
	vec2 ga = vec2(dFdx(a_raw), dFdy(a_raw));
	if (bi >= 0 && sec >= 0) {
		float load = blade_load[bi];
		float a = a_raw;
		// Band of pushed water on the leading side of the blade: 12 mm empty-handed, up to 62 mm at full load.
		float bw = 0.012 + 0.05 * clamp(load, 0.0, 1.0);
		if (a > 0.0 && a < bw) {
			bead_u = a / bw;
			bead = clamp(4.0 * load, 0.0, 1.0) * smoothstep(1.0, 0.9, bead_u);
		}
		if (a <= 0.0) {
			float sw = since_wipe[bi * sectors + sec];
			trace = 0.35 * exp(-sw / 1.5) * step(0.6, hash11(floor(r * 400.0)));
		}
		cut = step(0.2, since_wipe[bi * sectors + sec]);
	} else if (bi >= 0) {
		float dmin = sweep_min - theta;
		float dmax = theta - sweep_max;
		if (dmin > 0.0) {
			deposit = edge_water[2 * bi] * smoothstep(0.06, 0.0, dmin);
		} else if (dmax > 0.0) {
			deposit = edge_water[2 * bi + 1] * smoothstep(0.06, 0.0, dmax);
		}
	}
	if (cov < 0.003 && bead <= 0.0 && deposit <= 0.003 && trace <= 0.003) {
		discard;
	}
	vec2 g = vec2(model_pos.x, dot(model_pos, slope_dir));
	vec3 big = drop_layer((g - big_offset) / 0.014, 0.8, min(cov * 1.25, 1.0), big_velocity, false, 0.35);
	vec3 small = drop_layer((g - small_offset + vec2(13.7, 4.1)) / 0.006, 0.65, cov, small_velocity, true, 0.15);
	big *= cut;
	float water = max(bead, deposit);
	float mask = clamp(big.x + small.x + water, 0.0, 1.0);
	// The bead is lensed across its width (toward the blade on one side, away on the other) and rimmed dark like a drop.
	vec2 bead_dir = length(ga) > 1e-9 ? normalize(ga) : vec2(0.0);
	vec2 refraction = -(big.yz * 0.06 + small.yz * 0.025) + bead_dir * (2.0 * bead_u - 1.0) * bead * 0.04;
	vec3 sharp = textureLod(screen_tex, SCREEN_UV + refraction, 0.0).rgb;
	vec3 blurred = textureLod(screen_tex, SCREEN_UV, film_blur * max(cov, trace)).rgb;
	float edge = clamp(length(big.yz) + length(small.yz) + bead * abs(2.0 * bead_u - 1.0), 0.0, 1.0);
	vec3 drop_color = sharp * (1.0 - 0.25 * edge * edge);
	ALBEDO = mix(blurred, drop_color, mask);
	ALPHA = clamp(max(max(mask, cov * 0.55), trace), 0.0, 1.0);
}
