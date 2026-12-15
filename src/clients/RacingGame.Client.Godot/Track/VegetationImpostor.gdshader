shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

// Imposteur 8 vues d'un arbre de VegetationField. Le quad (S x S m, pied au bord bas)
// est tourné autour de Y vers la caméra ; deux vues voisines de l'atlas sont mélangées. Fondu tramé par INSTANCE_CUSTOM
// (x = progression, y = 1 pour le niveau quitté), complémentaire de celui de Vegetation.gdshader.
uniform sampler2D atlas_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D atlas_n_tex : filter_linear_mipmap, repeat_disable;
uniform bool use_hash = true;
uniform float roughness_value : hint_range(0.0, 1.0) = 0.9;
uniform float specular_value : hint_range(0.0, 1.0) = 0.2;
uniform float backlight_scale = 0.45;
// Alpha rejeté sous ce seuil, sans trame : bords flous et mélange des deux vues (0 : rien ne change).
uniform float alpha_floor : hint_range(0.0, 0.45) = 0.0;
// Matrice de couleur vegetation.foliage (contrat), identité par défaut.
uniform mat3 color_tone = mat3(1.0);
// Vent (WindImpostors) : le haut du quad se décale comme le tronc des arbres 3D.
uniform bool wind = false;
uniform float height_m = 10.0;

#include "res://Track/Wind.gdshaderinc"
#include "res://Track/Season.gdshaderinc"

// Saisons : hachage de l'arbre (position du pied).
varying flat float tree_h;
varying float fade;
varying float outgoing;
// Plat et lu en entier : interpolé, il vaudrait k ± epsilon d'un pixel à l'autre.
varying flat float view0;
varying float blend;
varying vec3 axis_x;
varying vec3 axis_z;

float bayer4(vec2 frag) {
	ivec2 p = ivec2(frag) & ivec2(3);
	int i = p.x + p.y * 4;
	const float m[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void vertex() {
	fade = INSTANCE_CUSTOM.x;
	outgoing = INSTANCE_CUSTOM.y;
	vec3 root = MODEL_MATRIX[3].xyz;
	tree_h = rgs_hash(root);
	float sc = length(MODEL_MATRIX[1].xyz);
	vec3 ax = normalize(MODEL_MATRIX[0].xyz);
	vec3 az = normalize(MODEL_MATRIX[2].xyz);
	axis_x = ax;
	axis_z = az;
	vec3 to_cam = INV_VIEW_MATRIX[3].xyz - root;
	vec2 d = normalize(to_cam.xz + vec2(1e-6));
	// Direction pied -> caméra en repère local de l'arbre (lacet retiré), azimut depuis +Z vers +X.
	float lx = dot(vec3(d.x, 0.0, d.y), ax);
	float lz = dot(vec3(d.x, 0.0, d.y), az);
	float phi = atan(lx, lz);
	if (phi < 0.0) phi += TAU;
	float q = phi / (TAU / 8.0);
	float k0 = floor(q);
	blend = q - k0;
	view0 = mod(k0, 8.0);
	// Panneau vertical tourné vers la caméra.
	vec3 right = vec3(d.y, 0.0, -d.x);
	vec3 front = vec3(d.x, 0.0, d.y);
	if (wind) {
		// Même déplacement que le tronc, projeté sur l'axe droit du quad, pondéré par la hauteur au carré.
		float lean = rgw_trunk(root, VERTEX.y * sc, height_m * sc, TIME);
		VERTEX.x += lean * dot(vec2(rg_wind.x, rg_wind.y), vec2(right.x, right.z)) / sc;
	}
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right * sc, 0.0), vec4(0.0, sc, 0.0, 0.0), vec4(front * sc, 0.0), vec4(root, 1.0));
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

vec2 cell_uv(float k, vec2 uv) {
	// Case en entiers : mod et floor en flottant basculent de case à k = 4 ou 8, les dérivées d'UV explosent, le mipmap le
	// plus grossier est lu et son alpha moyen trace des rectangles pointillés (alpha haché) dans le ciel.
	int view = int(k + 0.5) % 8;
	vec2 cell = vec2(float(view % 4), float(view / 4));
	// Marge d'un demi-texel pour ne pas mordre sur la case voisine.
	vec2 inner = clamp(uv, vec2(0.5 / 512.0), vec2(1.0 - 0.5 / 512.0));
	return (cell + inner) / vec2(4.0, 2.0);
}

vec3 view_normal(float k, vec2 uv) {
	vec3 n = texture(atlas_n_tex, cell_uv(k, uv)).xyz * 2.0 - 1.0;
	float theta = k * (TAU / 8.0);
	// Repère de la vue k : droite, haut, vers la caméra (azimut theta depuis +Z vers +X), puis lacet de l'arbre.
	vec3 right = vec3(cos(theta), 0.0, -sin(theta));
	vec3 front = vec3(sin(theta), 0.0, cos(theta));
	vec3 local = right * n.x + vec3(0.0, 1.0, 0.0) * n.y + front * n.z;
	return axis_x * local.x + vec3(0.0, 1.0, 0.0) * local.y + axis_z * local.z;
}

void fragment() {
	if (fade < 1.0) {
		float b = bayer4(FRAGCOORD.xy);
		if (outgoing > 0.5 ? b <= fade : b > fade) discard;
	}
	float k0 = view0;
	float k1 = mod(k0 + 1.0, 8.0);
	vec4 c0 = texture(atlas_tex, cell_uv(k0, UV));
	vec4 c1 = texture(atlas_tex, cell_uv(k1, UV));
	vec4 base = mix(c0, c1, blend);
	// Saisons : pixels de feuillage retirés par plaquettes de l'atlas ; l'imposteur nu (_imp_bare) les remplace sous Leaf 0,1.
	if (season_on && rgs_hash(vec3(floor(UV * 48.0), k0)) >= rgs_leaf(tree_h)) discard;
	if (use_hash) {
		ALPHA = clamp((base.a - alpha_floor) / (1.0 - 2.0 * alpha_floor), 0.0, 1.0);
		ALPHA_HASH_SCALE = 1.0;
	} else if (base.a < 0.5) {
		discard;
	}
	ALBEDO = max(color_tone * rgs_color(base.rgb, tree_h), vec3(0.0));
	vec3 wn = normalize(mix(view_normal(k0, UV), view_normal(k1, UV), blend));
	NORMAL = (VIEW_MATRIX * vec4(wn, 0.0)).xyz;
	ROUGHNESS = roughness_value;
	SPECULAR = specular_value;
	BACKLIGHT = ALBEDO * backlight_scale;
}
