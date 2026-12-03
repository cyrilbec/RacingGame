#[compute]
#version 450

// Mirage de chaleur (plan 37, prompt 14, contrat-post.md « Mirage ») : au ras de la route, au loin (plus de 40 m de la caméra, moins de 1,5 m au-dessus
// de la route, direction de vue presque horizontale), la couleur est relue avec un décalage vertical de bruit (ondulation) et mélangée à 60 % avec la
// couleur lue 4 px plus haut près de l'horizon (reflet du ciel). Deux passes (setup.x) : 1 copie la couleur dans color_copy (TextureCopy n'est pas
// permis sur la couche de couleur), 0 lit la copie. Position monde reconstruite depuis la profondeur (profondeur inversée de Godot).

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(rgba16f, set = 0, binding = 0) uniform image2D color_image;
layout(set = 0, binding = 1) uniform sampler2D depth_texture;
layout(rgba16f, set = 0, binding = 2) uniform image2D color_copy;

// Début du SceneData de Godot (scene_data_inc.glsl) : projection, son inverse et la transformation de la caméra (vue vers monde).
layout(set = 0, binding = 3, std140) uniform SceneDataBlock {
	mat4 projection_matrix;
	mat4 inv_projection_matrix;
	mat4 inv_view_matrix;
} scene;

layout(push_constant, std430) uniform Params {
	vec4 haze;   // x : chaleur 0..1 ; y : temps (s) ; z : décalage max (px) ; w : part de ciel (0,6)
	vec4 limits; // x : distance mini (m) ; y : hauteur max au-dessus de la route (m) ; z : hauteur de la caméra au-dessus de la route (m) ; w : zone du reflet (pente de vue)
	vec4 depth_terms; // x, y : projection[2][2] et projection[3][2] (profondeur inversée : distance = y / (profondeur + x))
	ivec4 setup; // x : passe (0 mirage, 1 copie)
} params;

const float DISTANCE_RAMP = 20.0;
const float NEAR_TOLERANCE = 0.9;
const vec2 DRIFT = vec2(0.8, 1.7);
const float NOISE_SCALE = 0.35;
const float NOISE_GAIN = 1.8; // le bruit de valeur dépasse rarement 0,5 : gain puis bornage pour atteindre le décalage max
const int SKY_ROWS = 4;

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y) * 2.0 - 1.0;
}

float linear_depth(float depth) {
	return params.depth_terms.y / (depth + params.depth_terms.x);
}

void main() {
	ivec2 size = imageSize(color_image);
	ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
	if (pixel.x >= size.x || pixel.y >= size.y) {
		return;
	}
	if (params.setup.x == 1) {
		imageStore(color_copy, pixel, imageLoad(color_image, pixel));
		return;
	}
	float depth = texelFetch(depth_texture, pixel, 0).r;
	if (depth <= 0.0) {
		return; // ciel
	}
	vec2 uv = (vec2(pixel) + 0.5) / vec2(size);
	vec4 view4 = scene.inv_projection_matrix * vec4(uv * 2.0 - 1.0, depth, 1.0);
	vec3 position = (scene.inv_view_matrix * vec4(view4.xyz / view4.w, 1.0)).xyz;
	vec3 offset = position - scene.inv_view_matrix[3].xyz;
	float distance_m = length(offset);
	float slope = offset.y / distance_m; // composante verticale de la direction de vue
	float height = position.y - (scene.inv_view_matrix[3].y - params.limits.z); // au-dessus de la route (approximation : route sous la caméra)

	float mask = smoothstep(params.limits.x, params.limits.x + DISTANCE_RAMP, distance_m)
		* (1.0 - smoothstep(params.limits.y - 0.5, params.limits.y, height))
		* smoothstep(-params.limits.y, -params.limits.y + 0.5, height)
		* (1.0 - smoothstep(0.03, 0.08, abs(slope)))
		* params.haze.x;
	if (mask <= 0.001) {
		return;
	}

	// Ondulation : décalage vertical, relecture linéaire de la copie. Aucun décalage vers un pixel nettement plus proche (carrosserie, bord d'objet).
	float noise = 0.65 * value_noise(position.xz * NOISE_SCALE + params.haze.y * DRIFT)
		+ 0.35 * value_noise(position.xz * NOISE_SCALE * 2.3 + params.haze.y * DRIFT * 1.7 + 17.0);
	float shift = mask * params.haze.z * clamp(noise * NOISE_GAIN, -1.0, 1.0);
	int shifted_row = clamp(pixel.y + int(round(shift)), 0, size.y - 1);
	float shifted_depth = texelFetch(depth_texture, ivec2(pixel.x, shifted_row), 0).r;
	if (shifted_depth > 0.0 && linear_depth(shifted_depth) < linear_depth(depth) * NEAR_TOLERANCE) {
		shift = 0.0;
	}
	float row = float(pixel.y) + shift;
	int row0 = clamp(int(floor(row)), 0, size.y - 1);
	int row1 = min(row0 + 1, size.y - 1);
	vec4 color = mix(imageLoad(color_copy, ivec2(pixel.x, row0)), imageLoad(color_copy, ivec2(pixel.x, row1)), fract(row));

	// Reflet du ciel : entre l'horizon et la limite basse de la zone, couleur lue 4 px plus haut.
	float zone = clamp(1.0 + slope / params.limits.w, 0.0, 1.0) * step(slope, 0.0);
	if (zone > 0.0) {
		vec4 sky = imageLoad(color_copy, ivec2(pixel.x, max(pixel.y - SKY_ROWS, 0)));
		color = mix(color, sky, params.haze.w * zone * mask);
	}
	imageStore(color_image, pixel, color);
}
