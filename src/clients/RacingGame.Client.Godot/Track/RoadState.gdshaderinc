// État de la route (gomme, billes, débris, eau) lu dans les uniformes globaux publiés par RoadStateTextures.
// Contrat : docs/plans/archives/37-rendu-piste/contrat-etat-route.md. Valeur nulle par défaut : sans données, rien ne change.

global uniform sampler2D rg_road_rubber : filter_nearest, repeat_disable;   // RGB8 gomme, billes, débris
global uniform sampler2D rg_road_water : filter_nearest, repeat_disable;    // R8 eau
global uniform vec4 rg_road_grid;         // station_cells, lateral_cells, texture_width, road_length
global uniform vec4 rg_road_grid_b;       // half_width, water_station_cells, water_lateral_cells, water_texture_width
global uniform vec4 rg_road_water_look;   // water_half_width, wetness, wetness_reference, rain_density
global uniform vec4 rg_road_flags;        // has_rubber, has_water, debug_mode (0 aucun, 1 coordonnées, 2 classement), réservé

bool road_valid(vec2 uv2) {
	return uv2.y < 500.0 && rg_road_grid.w > 0.0 && abs(uv2.x) + abs(uv2.y) > 0.0;
}

float road_noise(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

vec3 road_rubber_cell(int station, int lateral) {
	int cells = int(rg_road_grid.x);
	int s = (station % cells + cells) % cells;
	int l = clamp(lateral, 0, int(rg_road_grid.y) - 1);
	int width = int(rg_road_grid.z);
	return texelFetch(rg_road_rubber, ivec2(s % width, (s / width) * int(rg_road_grid.y) + l), 0).rgb;
}

// Profondeur d'eau (m) d'une cellule : l'octet vaut 255 * sqrt(h / 5 mm).
float road_water_cell(int station, int lateral) {
	int cells = int(rg_road_grid_b.y);
	int s = (station % cells + cells) % cells;
	int l = clamp(lateral, 0, int(rg_road_grid_b.z) - 1);
	int width = int(rg_road_grid_b.w);
	float v = texelFetch(rg_road_water, ivec2(s % width, (s / width) * int(rg_road_grid_b.z) + l), 0).r;
	return 0.005 * v * v;
}

// Gomme, billes, débris de 0 à 1, interpolés entre les quatre cellules voisines. so = (mod(s, L), décalage).
vec3 road_rubber(vec2 so) {
	if (rg_road_flags.x < 0.5 || abs(so.y) > rg_road_grid_b.x) return vec3(0.0);
	float length_m = rg_road_grid.w;
	float s = mod(so.x, length_m) / length_m * rg_road_grid.x;
	float l = (so.y + rg_road_grid_b.x) / (2.0 * rg_road_grid_b.x) * (rg_road_grid.y - 1.0);
	int si = int(floor(s));
	int li = int(floor(l));
	return mix(mix(road_rubber_cell(si, li), road_rubber_cell(si, li + 1), fract(l)),
			mix(road_rubber_cell(si + 1, li), road_rubber_cell(si + 1, li + 1), fract(l)), fract(s));
}

// Profondeur d'eau h (m), interpolée entre les quatre cellules voisines.
float road_water_depth(vec2 so) {
	if (rg_road_flags.y < 0.5 || abs(so.y) > rg_road_water_look.x) return 0.0;
	float length_m = rg_road_grid.w;
	float s = mod(so.x, length_m) / length_m * rg_road_grid_b.y;
	float l = (so.y + rg_road_water_look.x) / (2.0 * rg_road_water_look.x) * (rg_road_grid_b.z - 1.0);
	int si = int(floor(s));
	int li = int(floor(l));
	return mix(mix(road_water_cell(si, li), road_water_cell(si, li + 1), fract(l)),
			mix(road_water_cell(si + 1, li), road_water_cell(si + 1, li + 1), fract(l)), fract(s));
}

// Gradient de hauteur d'ondulations : une goutte par case de 25 cm, anneau qui s'étend puis s'éteint.
vec2 road_ripple_gradient(vec2 p, float time, float density) {
	vec2 grad = vec2(0.0);
	vec2 id = floor(p);
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 c = id + vec2(float(i), float(j));
			float h1 = road_noise(c);
			float h2 = road_noise(c + 17.3);
			float h3 = road_noise(c + 41.7);
			if (h3 > density) continue;
			vec2 d = p - (c + vec2(h1, h2));
			float r = length(d);
			float phase = fract(time / (0.8 + 0.6 * h1) + h2);
			float ring = r - phase * 0.75;
			float envelope = (1.0 - phase) * exp(-ring * ring * 90.0);
			grad += envelope * cos(ring * 38.0) * d / max(r, 1e-3);
		}
	}
	return grad;
}

// Gomme, billes, débris.
void road_rubber_apply(vec2 so, inout vec3 albedo, inout float roughness, inout float specular) {
	float wetness = rg_road_water_look.y;
	vec3 amounts = road_rubber(so);
	if (amounts.x + amounts.y + amounts.z > 0.0) {
		float grains = smoothstep(0.64, 0.88, road_noise(floor(so * 75.0)));
		float rubber_alpha = 0.55 * amounts.x;
		float marbles_alpha = 0.8 * amounts.y * grains;
		float debris_alpha = 0.7 * amounts.z * (0.55 + 0.45 * road_noise(floor(so * 115.0)));
		float under_alpha = marbles_alpha + rubber_alpha * (1.0 - marbles_alpha);
		float base_alpha = debris_alpha + under_alpha * (1.0 - debris_alpha);
		vec3 under_color = mix(vec3(0.035), vec3(0.075), marbles_alpha / max(under_alpha, 0.0001));
		vec3 debris_color = mix(vec3(0.19, 0.17, 0.14), vec3(0.31, 0.28, 0.23), road_noise(floor(so * 115.0) + 19.0));
		vec3 base_color = mix(under_color, debris_color, debris_alpha / max(base_alpha, 0.0001));
		float base_roughness = mix(mix(mix(0.62, 0.2, wetness), 0.96, marbles_alpha / max(under_alpha, 0.0001)), 0.98,
				debris_alpha / max(base_alpha, 0.0001));
		albedo = mix(albedo, base_color, base_alpha);
		roughness = mix(roughness, base_roughness, base_alpha);
		specular = mix(specular, 0.5, base_alpha);
	}
}

// Eau : w = 1 - exp(-h / H0) ; au-delà de 1 mm, eau stagnante (miroir sombre, rugosité 0,02, ondulations).
// view_matrix : VIEW_MATRIX du fragment (les fonctions n'y accèdent pas), pour courber la normale en repère vue.
// kind : 0 route, 1 vibreur (eau stagnante réduite à 30 % sur la peinture).
void road_water_apply(vec2 so, vec3 world_pos, float time, inout vec3 albedo, inout float roughness, inout float specular,
		inout vec3 normal_view, mat4 view_matrix, float kind) {
	float reference = max(rg_road_water_look.z, 1e-6);
	float depth = road_water_depth(so);
	if (depth > 0.0) {
		float w = 1.0 - exp(-depth / reference);
		float standing = smoothstep(0.0005, 0.0015, depth) * mix(1.0, 0.3, kind);
		float water_alpha = mix(0.35 * w, 0.72, standing);
		albedo = mix(albedo, vec3(0.012, 0.016, 0.02), water_alpha);
		roughness = mix(mix(roughness, 0.05, w), 0.02, standing);
		specular = mix(specular, 0.65, standing);
		if (standing > 0.0 && rg_road_water_look.w > 0.0) {
			vec2 g = road_ripple_gradient(world_pos.xz * 4.0, time, rg_road_water_look.w) * (0.1 * standing);
			normal_view = normalize(normal_view + (view_matrix * vec4(g.x, 0.0, g.y, 0.0)).xyz);
		}
	}
}

// Gomme, billes, débris puis eau appliqués aux sorties opaques.
void road_state_apply_kind(vec2 so, vec3 world_pos, float time, inout vec3 albedo, inout float roughness, inout float specular,
		inout vec3 normal_view, mat4 view_matrix, float kind) {
	road_rubber_apply(so, albedo, roughness, specular);
	road_water_apply(so, world_pos, time, albedo, roughness, specular, normal_view, view_matrix, kind);
}

// Part d'une surface en dur que la carte d'eau ne couvre pas : 1 au-delà de la bande (fondu sur 1,5 m) ou sans carte.
float road_water_uncovered(vec2 so) {
	if (rg_road_flags.y < 0.5) return 1.0;
	return smoothstep(rg_road_water_look.x - 1.5, rg_road_water_look.x, abs(so.y));
}

// Film d'eau des surfaces en dur hors carte (dégagements, bas-côtés bétonnés, route au-delà de la bande) : w vaut
// l'humidité hors piste ; même assombrissement et même rugosité que la route mouillée, sans eau stagnante.
void paved_wet_film(float w, inout vec3 albedo, inout float roughness) {
	albedo = mix(albedo, vec3(0.012, 0.016, 0.02), 0.35 * w);
	roughness = mix(roughness, 0.05, w);
}

void road_state_apply(vec2 so,vec3 world_pos, float time, inout vec3 albedo, inout float roughness, inout float specular,
		inout vec3 normal_view, mat4 view_matrix) {
	road_state_apply_kind(so, world_pos, time, albedo, roughness, specular, normal_view, view_matrix, 0.0);
}

// Diagnostic : 1 = bandes de 5 m en abscisse et lignes de 1 m en décalage ; 2 = route verte, vibreur bleu. Sorties
// opaques sans émission. Retourne vrai si le mode est actif (le shader saute alors le reste de l'état de route).
bool road_debug_apply(vec2 so, float kind, inout vec3 albedo, inout float roughness, inout float specular) {
	int mode = int(rg_road_flags.z + 0.5);
	if (mode == 1) {
		float band = mod(floor(so.x / 5.0), 2.0);
		vec3 color = mix(vec3(0.9, 0.35, 0.1), vec3(0.95, 0.9, 0.2), band);
		float line = step(abs(fract(so.y + 0.5) - 0.5), 0.03);
		albedo = mix(color, vec3(0.02), line);
	} else if (mode == 2) {
		albedo = kind > 0.5 ? vec3(0.05, 0.2, 0.95) : vec3(0.05, 0.85, 0.1);
	} else {
		return false;
	}
	roughness = 1.0;
	specular = 0.0;
	return true;
}
