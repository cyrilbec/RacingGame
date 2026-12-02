// Multilayer car surface (plan 36, contrat-carsurface.md): source material copy, flakes, clearcoat, pearl flip, orange peel.
// Car frame: model positions and normals (X right, Y up, Z back), in metres.

// Copy of the source StandardMaterial3D.
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_tex : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool use_normal = false;
uniform float normal_scale : hint_range(-16.0, 16.0) = 1.0;
uniform float metallic : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D metallic_tex : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 metallic_ch = vec4(1.0, 0.0, 0.0, 0.0);
uniform float roughness : hint_range(0.0, 1.0) = 1.0;
uniform sampler2D roughness_tex : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 roughness_ch = vec4(1.0, 0.0, 0.0, 0.0);
uniform vec3 emission : source_color = vec3(0.0);
uniform sampler2D emission_tex : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float emission_energy = 0.0;
uniform float alpha_scissor = -1.0;

// Role and paint.
uniform float role_paint = 0.0;
uniform float clearcoat_amount = 0.0;
uniform float clearcoat_rough = 0.03;
uniform float flake_amount = 0.0;
uniform float flake_density = 900.0;   // cells per metre
uniform float flake_normal = 0.15;
uniform vec3 flip_color : source_color = vec3(1.0);
uniform float flip_amount = 0.0;
uniform float orange_peel = 0.012;

// Reserved for the next prompts (neutral values).
uniform mat4 car_world_to_local = mat4(1.0);
uniform sampler3D ao_volume : hint_default_white, filter_linear, repeat_disable;
uniform vec3 ao_min = vec3(0.0);
uniform vec3 ao_size = vec3(1.0);
uniform float ao_strength = 0.0;
uniform float ground_y = 0.0;
uniform vec3 wheel_center[4];
uniform float wheel_radius = 0.0;
uniform float dirt_spray = 0.0;
uniform float dirt_front = 0.0;
uniform float dirt_top = 0.0;
uniform float wet = 0.0;
uniform float brake_dust = 0.0;
uniform vec4 scratch = vec4(0.0);
uniform float role_carbon = 0.0;
uniform float role_rim = 0.0;
uniform float role_disc = 0.0;
uniform vec4 disc_glow = vec4(0.0);
uniform float speed_mps = 0.0;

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

void fragment() {
	vec2 uv = UV * uv1_scale.xy + uv1_offset.xy;
	vec4 tex = texture(albedo_tex, uv);
	vec4 col = albedo_color * tex;
	vec3 nrm = normalize(NORMAL);

	if (use_normal) {
		// Tangent frame from screen derivatives (the glTF import does not always carry tangents). Green points toward decreasing v.
		vec3 dp1 = dFdx(VERTEX);
		vec3 dp2 = dFdy(VERTEX);
		vec2 duv1 = dFdx(uv);
		vec2 duv2 = dFdy(uv);
		vec3 dp2perp = cross(dp2, nrm);
		vec3 dp1perp = cross(nrm, dp1);
		vec3 t = dp2perp * duv1.x + dp1perp * duv2.x;
		vec3 b = -(dp2perp * duv1.y + dp1perp * duv2.y);
		float invmax = inversesqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
		vec3 n = texture(normal_tex, uv).xyz * 2.0 - 1.0;
		n.xy *= normal_scale;
		n.z = sqrt(max(0.0, 1.0 - dot(n.xy, n.xy)));
		nrm = normalize(mat3(t * invmax, b * invmax, nrm) * n);
	}

	float m = metallic * dot(texture(metallic_tex, uv), metallic_ch);
	float r = roughness * dot(texture(roughness_tex, uv), roughness_ch);
	float w = role_paint * m;
	float coat = clearcoat_amount * (1.0 - smoothstep(0.6, 0.9, r));

	// Flakes: one random normal per cell of the car frame, faded out when a pixel covers several cells.
	vec3 scaled = v_car_pos * flake_density;
	vec3 h = hash33(floor(scaled)) * 2.0 - 1.0;
	float f = flake_amount * w * (1.0 - smoothstep(0.4, 1.0, length(fwidth(scaled))));
	nrm = normalize(nrm + f * flake_normal * h);
	m = mix(m, 1.0, f * 0.8);
	r = mix(r, 0.28, f);

	// Orange peel.
	nrm = normalize(nrm + orange_peel * (valeur_bruit3(v_car_pos * 40.0) - 0.5) * 2.0);

	// Pearl flip at grazing angle.
	vec3 albedo = mix(col.rgb, flip_color, flip_amount * pow(1.0 - clamp(dot(nrm, VIEW), 0.0, 1.0), 2.0));

	// Surface state (prompt 05): dirt, rain, brake dust, scratches. All uniforms are 0 on a clean car.
	vec3 pos = v_car_pos;
	vec3 cn = v_car_nrm;
	float grain = valeur_bruit3(pos * 6.0).x * 0.6 + valeur_bruit3(pos * 25.0).x * 0.4;
	float clearcoat_r = clearcoat_rough;
	float dirt = 0.0;
	if (dirt_spray + dirt_front + dirt_top > 0.0) {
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
		dirt = max(max(smoothstep(1.0 - dirt_spray, 1.25 - dirt_spray, e_spray * k),
				smoothstep(1.0 - dirt_front, 1.25 - dirt_front, e_front * k) * 0.7),
				smoothstep(1.0 - dirt_top, 1.25 - dirt_top, e_top * k));
	}
	if (dirt > 0.0) {
		vec3 dirt_color = mix(vec3(0.42, 0.38, 0.32), vec3(0.18, 0.15, 0.11), wet);
		albedo = mix(albedo, dirt_color, dirt * 0.7);
		r = mix(r, mix(0.85, 0.45, wet), dirt);
		coat *= 1.0 - dirt;
		m *= 1.0 - dirt;
	}

	if (wet > 0.0) {
		clearcoat_r = mix(clearcoat_r, 0.02, wet);
		r *= 1.0 - 0.5 * wet * (1.0 - coat);
		albedo *= 1.0 - 0.25 * wet * (1.0 - coat) * (1.0 - m);
		float free_dirt = 1.0 - dirt;
		// Droplets: one random dome per cell of the car frame, gone once the car goes fast.
		if (cn.y > 0.2) {
			vec3 cell_p = pos * 60.0;
			vec3 cell = floor(cell_p);
			vec3 hh = hash33(cell);
			float present = step(hh.x, wet * 0.6 * (1.0 - smoothstep(5.0, 15.0, speed_mps)));
			vec3 d = cell_p - (cell + 0.2 + 0.6 * hh.yzx);
			d -= cn * dot(d, cn);
			float dist = length(d);
			float fade = (1.0 - smoothstep(0.4, 1.0, length(fwidth(cell_p)))) * present * (1.0 - smoothstep(0.25, 0.35, dist)) * free_dirt;
			if (fade > 0.0) {
				vec3 g = d / sqrt(max(0.1225 - dist * dist, 0.0025)) * 0.6;
				g *= min(1.0, 1.2 / max(length(g), 1e-4));
				mat3 car_to_view = mat3(VIEW_MATRIX) * transpose(mat3(car_world_to_local));
				nrm = normalize(nrm + fade * (car_to_view * g));
				r = mix(r, 0.05, fade);
			}
		}
		// Runs on vertical surfaces: pulled down at rest, back along the body at speed.
		if (abs(cn.y) < 0.5) {
			vec3 dir = normalize(mix(vec3(0.0, -1.0, 0.0), vec3(0.0, 0.0, 1.0), clamp(speed_mps / 25.0, 0.0, 1.0)));
			dir = normalize(dir - cn * dot(dir, cn));
			vec3 side = cross(cn, dir);
			float along = dot(pos, dir) - TIME * (0.3 + speed_mps * 0.05);
			float run = valeur_bruit3(vec3(dot(pos, side) * 40.0, along * 4.0, 0.0)).x;
			float run_mask = smoothstep(0.7, 0.8, run) * wet * (1.0 - smoothstep(0.3, 0.5, abs(cn.y))) * free_dirt;
			r = mix(r, 0.05, run_mask);
			albedo *= 1.0 - 0.15 * run_mask;
		}
	}

	if (role_rim > 0.0) {
		float dust = brake_dust * 0.7 * grain;
		albedo = mix(albedo, vec3(0.12, 0.11, 0.10), dust);
		r = mix(r, 0.7, dust);
	}

	if (dot(scratch, vec4(1.0)) > 0.0) {
		vec3 box = ((pos - ao_min) / ao_size) * 2.0 - 1.0;
		float s = dot(scratch, vec4(smoothstep(0.55, 0.85, -box.z), smoothstep(0.55, 0.85, box.z),
				smoothstep(0.55, 0.85, -box.x), smoothstep(0.55, 0.85, box.x)));
		float mark = clamp(s, 0.0, 1.0) * step(0.8, valeur_bruit3(pos * vec3(8.0, 120.0, 3.0)).x);
		coat *= 1.0 - mark;
		m *= 1.0 - mark;
		r = mix(r, 0.6, mark);
		albedo = mix(albedo, vec3(mix(0.55, 0.05, role_carbon)), mark);
	}
	NORMAL = nrm;

	// Baked occlusion (neutral while ao_strength is 0); the volume is read in the car frame, pushed out along the normal.
	AO = mix(1.0, texture(ao_volume, (v_car_pos + v_car_nrm * 0.03 - ao_min) / ao_size).r, ao_strength);
	AO_LIGHT_AFFECT = 0.15;

	ALBEDO = albedo;
	METALLIC = m;
	ROUGHNESS = r;
	CLEARCOAT = coat;
	CLEARCOAT_ROUGHNESS = clearcoat_r;
	if (emission_energy > 0.0)
		EMISSION = emission * texture(emission_tex, uv).rgb * emission_energy;
	if (role_disc > 0.0)
		EMISSION += disc_glow.rgb * disc_glow.a;
	ALPHA = alpha_scissor >= 0.0 ? col.a : 1.0;
	ALPHA_SCISSOR_THRESHOLD = alpha_scissor;
}
