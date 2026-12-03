#[compute]
#version 450

// Ombres de nuages (plan 37, prompt 11, contrat-nuages.md « Ombres de nuages ») : pour chaque pixel hors ciel, position monde reconstruite
// depuis la profondeur (profondeur inversée de Godot), projetée vers le soleil sur le plan médian de la couche, puis couverture lue dans
// rg_cloud_coverage (densité sans détail ni dôme). La couleur est assombrie de `strength * d`.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(rgba16f, set = 0, binding = 0) uniform image2D color_image;
layout(set = 0, binding = 1) uniform sampler2D depth_texture;
layout(set = 0, binding = 2) uniform sampler2D coverage_texture;

// Début du SceneData de Godot (scene_data_inc.glsl) : projection, son inverse et la transformation de la caméra (vue vers monde).
layout(set = 0, binding = 3, std140) uniform SceneDataBlock {
	mat4 projection_matrix;
	mat4 inv_projection_matrix;
	mat4 inv_view_matrix;
} scene;

layout(push_constant, std430) uniform Params {
	vec4 sun;           // xyz : direction vers le soleil ; w : force (0,65 * 0,6 * (1 - pluie) * raccord d'horizon)
	vec4 cloud;         // décalage x (m), décalage z (m), couverture 0..1, altitude de base (m)
	vec4 cloud_b;       // épaisseur (m), réservé
} params;

void main() {
	ivec2 size = imageSize(color_image);
	ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
	if (pixel.x >= size.x || pixel.y >= size.y) {
		return;
	}
	float depth = texelFetch(depth_texture, pixel, 0).r;
	if (depth <= 0.0) {
		return; // ciel
	}
	vec2 uv = (vec2(pixel) + 0.5) / vec2(size);
	vec4 view4 = scene.inv_projection_matrix * vec4(uv * 2.0 - 1.0, depth, 1.0);
	vec3 position = (scene.inv_view_matrix * vec4(view4.xyz / view4.w, 1.0)).xyz;

	float mid_altitude = params.cloud.w + 0.5 * params.cloud_b.x;
	vec3 cloud_point = position + params.sun.xyz * ((mid_altitude - position.y) / params.sun.y);
	float cover = textureLod(coverage_texture, (cloud_point.xz + params.cloud.xy) / 12000.0, 0.0).r;
	float coverage = params.cloud.z;
	float density = clamp((cover - (1.0 - coverage)) / max(coverage, 0.05), 0.0, 1.0);

	vec4 color = imageLoad(color_image, pixel);
	color.rgb *= 1.0 - params.sun.w * density;
	imageStore(color_image, pixel, color);
}
