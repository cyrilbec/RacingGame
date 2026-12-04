shader_type spatial;
render_mode cull_disabled;

// Visual deformation of a tire (squash, sidewall bulge, contact shift). GLSL twin of TireDeformationVisualizer.Displace
// (src/RacingGame.Physics/Presentation): same steps, same order, same names. Everything is in the local space of the mesh.
// Normals are left unchanged (known limit: the shading of the flattened tread keeps the round tire's normals).

// Per instance: the frame of the wheel (it does not spin with the wheel) and the shape, all expressed in local mesh units.
instance uniform vec3 tire_center = vec3(0.0);
instance uniform vec3 tire_axle = vec3(1.0, 0.0, 0.0);      // unit, toward +Y ISO (the left of the vehicle)
instance uniform vec3 tire_forward = vec3(0.0, 0.0, 1.0);   // unit, toward the front of the wheel
instance uniform vec3 tire_down = vec3(0.0, -1.0, 0.0);     // unit, toward the ground
instance uniform vec4 tire_shape = vec4(0.0);               // delta (radial), vy (lateral), vx (longitudinal), phi (rad)
instance uniform vec4 tire_geometry = vec4(0.35, 0.23, 0.15, 0.6); // R, Rb, W, kb
instance uniform vec4 tire_control = vec4(0.0, 0.0, 0.0, 0.0);    // enabled 0/1, cInf
instance uniform float tyre_wear01 = 0.0;                         // 0 new .. 1 worn out
instance uniform float tyre_temp_c = 0.0;                         // surface temperature (deg C); 0 = unknown

// Shared by material: the original StandardMaterial3D of the tire.
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float roughness : hint_range(0.0, 1.0) = 1.0;
uniform sampler2D roughness_texture : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 roughness_texture_channel = vec4(1.0, 0.0, 0.0, 0.0);
uniform float metallic : hint_range(0.0, 1.0) = 0.0;
uniform bool use_normal = false;
uniform sampler2D normal_texture : hint_roughness_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_scale : hint_range(-16.0, 16.0) = 1.0;
uniform vec3 uv1_scale = vec3(1.0);
uniform vec3 uv1_offset = vec3(0.0);

// The processor functions cannot return early, so the algorithm lives in a helper.
vec3 deform(vec3 vertex) {
	float delta = tire_shape.x;
	float vy = tire_shape.y;
	float vx = tire_shape.z;
	float phi = tire_shape.w;
	float R = tire_geometry.x;
	float Rb = tire_geometry.y;
	float W = tire_geometry.z;
	float kb = tire_geometry.w;
	float cInf = tire_control.y;

	vec3 q = vertex - tire_center;
	float a = dot(q, tire_axle);
	float f = dot(q, tire_forward);
	float d = dot(q, tire_down);

	// 1. Radial distance; rim and disabled tires do not move.
	float rho = sqrt(f * f + d * d);
	if (rho <= Rb || rho < 1e-6) {
		return vertex;
	}

	// 2. Weight along the sidewall: 0 at the rim, 1 on the tread.
	float s = clamp((rho - Rb) / (R - Rb), 0.0, 1.0);
	float wr = s * s * (3.0 - 2.0 * s);

	// 3. Weight around the contact: 1 at its centre, 0 outside the influence angle.
	float cosTheta = d / rho;
	float wc = smoothstep(cInf, 1.0, cosTheta);

	// 4. Ground plane (tilted by phi) flattening the tread, C1 blend over the transition thickness t.
	float tanPhi = tan(phi);
	float t = 0.5 * (delta + W * abs(tanPhi));
	float h = R - delta - t / 2.0 - a * tanPhi;
	float e = d - h;
	float c = (t < 1e-6) ? max(e, 0.0) : (e >= t ? e - t / 2.0 : (e > 0.0 ? e * e / (2.0 * t) : 0.0));
	float dPrime = d - c;

	// 5. Sidewall bulge, outward from the wheel plane.
	float cTheta = max(0.0, R * cosTheta - (R - delta));
	float aPrime = a + sign(a) * kb * cTheta * sin(PI * s);

	// 6. Carcass shift of the contact patch.
	aPrime += vy * wr * wc;
	float fPrime = f + vx * wr * wc;

	// 7. Back to the local space of the mesh.
	return tire_center + tire_axle * aPrime + tire_forward * fPrime + tire_down * dPrime;
}

void vertex() {
	UV = UV * uv1_scale.xy + uv1_offset.xy;
	if (tire_control.x >= 0.5) {
		VERTEX = deform(VERTEX);
	}
}

void fragment() {
	vec2 base_uv = UV;
	vec4 albedo_tex = texture(albedo_texture, base_uv);
	ALBEDO = albedo_color.rgb * albedo_tex.rgb * (1.0 - 0.15 * tyre_wear01);
	METALLIC = metallic;
	float r = dot(texture(roughness_texture, base_uv), roughness_texture_channel) * roughness;
	ROUGHNESS = mix(r, r * 0.8, smoothstep(60.0, 100.0, tyre_temp_c));   // hot rubber is stickier, so a little glossier
	if (use_normal) {
		NORMAL_MAP = texture(normal_texture, base_uv).rgb;
		NORMAL_MAP_DEPTH = normal_scale;
	}
}
