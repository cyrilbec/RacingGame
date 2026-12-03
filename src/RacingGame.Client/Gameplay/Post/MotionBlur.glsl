#[compute]
#version 450

// Flou de mouvement (plan 37, prompt 13, contrat-post.md « Flou de mouvement »). La couche de vitesse de Godot ne contient que le mouvement propre
// des objets mobiles (voiture, particules) ; ailleurs elle vaut (-1, -1) : le mouvement de la caméra est alors reconstruit en reprojetant la
// position monde (profondeur) dans la vue de l'image précédente. Le segment (UV écran, précédent moins courant) est centré sur le pixel ;
// N échantillons de la copie de la couleur, décalés par bruit entrelacé. Deux passes (setup.y) : 1 copie la couleur dans color_copy
// (TextureCopy n'est pas permis sur la couche de couleur), 0 floute en lisant la copie. Les échantillons nettement plus proches que le
// centre (profondeur linéaire, plus de 5 %) ne contribuent pas : carrosserie et habitacle restent nets.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

layout(rgba16f, set = 0, binding = 0) uniform image2D color_image;
layout(set = 0, binding = 1) uniform sampler2D depth_texture;
layout(set = 0, binding = 2) uniform sampler2D velocity_texture;
layout(rgba16f, set = 0, binding = 3) uniform image2D color_copy;

// Matrices de la caméra posées par l'effet à chaque image (Godot ne donne pas la vue précédente) : inverse de projection * vue de l'image courante, puis
// projection * vue de l'image précédente (projections avec la gigue de FSR2, comme la profondeur).
layout(set = 0, binding = 4, std430) readonly buffer MatrixBlock {
	mat4 inv_view_projection;
	mat4 previous_view_projection;
} cameras;

layout(push_constant, std430) uniform Params {
	vec4 shutter; // x : obturateur (0,5) * clamp(dt_ref / dt, 0,5, 2) ; y : longueur max (px) ; z : seuil minimal (px) ; w : indice d'image
	vec4 depth_terms; // x, y : projection[2][2] et projection[3][2] (profondeur inversée : distance = y / (profondeur + x))
	ivec4 setup;  // x : nombre d'échantillons ; y : passe (0 flou, 1 copie)
} params;

const float NEAR_TOLERANCE = 0.95;

float linear_depth(float depth) {
	return params.depth_terms.y / (depth + params.depth_terms.x);
}

void main() {
	ivec2 size = imageSize(color_image);
	ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
	if (pixel.x >= size.x || pixel.y >= size.y) {
		return;
	}
	vec2 size_f = vec2(size);
	if (params.setup.y == 1) {
		imageStore(color_copy, pixel, imageLoad(color_image, pixel));
		return;
	}
	float depth = texelFetch(depth_texture, pixel, 0).r;
	if (depth <= 0.0) {
		return; // ciel
	}
	vec2 uv = (vec2(pixel) + 0.5) / size_f;
	vec2 velocity = texelFetch(velocity_texture, pixel, 0).xy;
	if (velocity.x < -0.999 && velocity.y < -0.999) {
		// Pas de vitesse d'objet : mouvement de la caméra seul, par reprojection de la position monde.
		vec4 world = cameras.inv_view_projection * vec4(uv * 2.0 - 1.0, depth, 1.0);
		vec4 previous = cameras.previous_view_projection * vec4(world.xyz / world.w, 1.0);
		velocity = previous.w > 1e-4 ? (previous.xy / previous.w) * 0.5 + 0.5 - uv : vec2(0.0);
	}
	vec2 velocity_px = velocity * size_f * params.shutter.x;
	float length_px = length(velocity_px);
	if (length_px < params.shutter.z) {
		return; // pixel immobile : couleur inchangée
	}
	if (length_px > params.shutter.y) {
		velocity_px *= params.shutter.y / length_px;
	}
	float center_depth = linear_depth(depth);
	vec4 center = imageLoad(color_image, pixel);

	float noise = fract(52.9829189 * fract(dot(vec2(pixel) + 5.588238 * params.shutter.w, vec2(0.06711056, 0.00583715))));
	int count = params.setup.x;
	vec3 sum = vec3(0.0);
	float weight = 0.0;
	for (int i = 0; i < count; i++) {
		float t = (float(i) + noise) / float(count) - 0.5;
		vec2 sample_uv = uv + velocity_px * t / size_f;
		ivec2 sample_pixel = clamp(ivec2(sample_uv * size_f), ivec2(0), size - 1);
		float sample_depth = textureLod(depth_texture, sample_uv, 0.0).r;
		if (sample_depth > 0.0 && linear_depth(sample_depth) < center_depth * NEAR_TOLERANCE) {
			continue; // plus proche que le centre : n'étale pas sur lui
		}
		sum += imageLoad(color_copy, sample_pixel).rgb;
		weight += 1.0;
	}
	if (weight > 0.0) {
		center.rgb = sum / weight;
	}
	imageStore(color_image, pixel, center);
}
