#[compute]
#version 450

// Ombres de nuages (plan 37, prompt 11, contrat-nuages.md « Ombres de nuages ») : pour chaque pixel hors ciel, position monde reconstruite
// depuis la profondeur (profondeur inversée de Godot), projetée vers le soleil sur le plan médian de la couche, puis couverture lue dans
// rg_cloud_coverage (densité sans détail ni dôme). Ombres lointaines (prompt 21, contrat-ombres-lointaines.md) : au-delà du début du fondu des
// cascades d'ombre de Godot, marche vers le soleil dans le champ de hauteur du circuit (far_height.bin) ; l'occlusion est pondérée par le
// complément du fondu des cascades. Ombre totale = max(nuages, k * occ * w), puis couleur *= 1 - ombre_totale * part_soleil.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(rgba16f, set = 0, binding = 0) uniform image2D color_image;
layout(set = 0, binding = 1) uniform sampler2D depth_texture;
layout(set = 0, binding = 2) uniform sampler2D coverage_texture;
layout(set = 0, binding = 4) uniform sampler2D far_height_texture;

// Début du SceneData de Godot (scene_data_inc.glsl) : projection, son inverse et la transformation de la caméra (vue vers monde).
layout(set = 0, binding = 3, std140) uniform SceneDataBlock {
	mat4 projection_matrix;
	mat4 inv_projection_matrix;
	mat4 inv_view_matrix;
} scene;

layout(push_constant, std430) uniform Params {
	vec4 sun;           // xyz : direction vers le soleil ; w : part de soleil direct ((1 - pluie) * raccord d'horizon * 0,6)
	vec4 cloud;         // décalage x (m), décalage z (m), couverture 0..1, altitude de base (m)
	vec4 cloud_b;       // épaisseur (m), assombrissement max des nuages (0 sans ombres de nuages), k (0 sans champ de hauteur), nombre de pas
	vec4 field_a;       // origine x, origine z, cell (m), baseY
	vec4 field_b;       // largeur W, hauteur H, distance max des ombres directionnelles D, début du fondu (fraction de D)
	vec4 extra;         // x : diagnostic (1 : occlusion x fondu en gris)
} params;

const float REACH = 400.0;

float interleaved_gradient_noise(vec2 pixel) {
	return fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
}

// Occlusion 0..1 par marche vers le soleil dans le champ de hauteur (t quadratique : pas fins près du point, larges au loin).
float far_occlusion(vec3 position, vec3 to_sun, vec2 pixel) {
	if (to_sun.y < 0.02) {
		return 0.0;
	}
	int steps = int(params.cloud_b.w);
	float jitter = interleaved_gradient_noise(pixel);
	vec2 origin = params.field_a.xy;
	float cell = params.field_a.z;
	vec2 field_size = params.field_b.xy;
	float occlusion = 0.0;
	for (int i = 0; i < steps; i++) {
		float u = (float(i) + 1.0 + jitter) / float(steps);
		float t = REACH * u * u;
		vec3 q = position + to_sun * t;
		vec2 uv = (q.xz - origin) / (cell * field_size);
		if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) {
			continue;
		}
		float h = textureLod(far_height_texture, uv, 0.0).r;
		if (h < -1000.0) {
			continue;
		}
		occlusion = max(occlusion, smoothstep(0.0, 2.0, h + params.field_a.w - q.y - (0.5 + 0.02 * t)));
		if (occlusion >= 1.0) {
			break;
		}
	}
	return occlusion;
}

void main() {
	ivec2 size = imageSize(color_image);
	ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
	if (pixel.x >= size.x || pixel.y >= size.y) {
		return;
	}
	bool debug_far = params.extra.x > 0.5;
	float depth = texelFetch(depth_texture, pixel, 0).r;
	if (depth <= 0.0) {
		if (debug_far) {
			imageStore(color_image, pixel, vec4(0.0, 0.0, 0.0, 1.0));
		}
		return; // ciel
	}
	vec2 uv = (vec2(pixel) + 0.5) / vec2(size);
	vec4 view4 = scene.inv_projection_matrix * vec4(uv * 2.0 - 1.0, depth, 1.0);
	vec3 view_position = view4.xyz / view4.w;
	vec3 position = (scene.inv_view_matrix * vec4(view_position, 1.0)).xyz;

	// Nuages : projection vers le soleil sur le plan médian de la couche.
	float cloud_shadow = 0.0;
	if (params.cloud_b.y > 0.0) {
		float mid_altitude = params.cloud.w + 0.5 * params.cloud_b.x;
		vec3 cloud_point = position + params.sun.xyz * ((mid_altitude - position.y) / params.sun.y);
		float cover = textureLod(coverage_texture, (cloud_point.xz + params.cloud.xy) / 12000.0, 0.0).r;
		float coverage = params.cloud.z;
		cloud_shadow = params.cloud_b.y * clamp((cover - (1.0 - coverage)) / max(coverage, 0.05), 0.0, 1.0);
	}

	// Ombres lointaines : complément du fondu des cascades de Godot (profondeur de vue, comme les cascades).
	float far_shadow = 0.0;
	float fade = 0.0;
	float occlusion = 0.0;
	if (params.cloud_b.z > 0.0) {
		float shadow_distance = params.field_b.z;
		float fade_start = params.field_b.w * shadow_distance;
		fade = clamp((-view_position.z - fade_start) / max(shadow_distance - fade_start, 1.0), 0.0, 1.0);
		if (fade > 0.0) {
			occlusion = far_occlusion(position, params.sun.xyz, vec2(pixel));
			far_shadow = params.cloud_b.z * occlusion * fade;
		}
	}

	if (debug_far) {
		imageStore(color_image, pixel, vec4(vec3(occlusion * fade), 1.0));
		return;
	}
	float total = max(cloud_shadow, far_shadow);
	if (total <= 0.0) {
		return;
	}
	vec4 color = imageLoad(color_image, pixel);
	color.rgb *= 1.0 - params.sun.w * total;
	imageStore(color_image, pixel, color);
}
