shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

uniform sampler2D rubber_map : filter_nearest, repeat_disable;
uniform sampler2D water_map : filter_nearest, repeat_disable;
uniform bool has_rubber = false;
uniform bool has_water = false;
uniform int station_cells = 1;
uniform int lateral_cells = 1;
uniform int texture_width = 1;
uniform float road_length = 1.0;
uniform float half_width = 1.0;
uniform int water_station_cells = 1;
uniform int water_lateral_cells = 1;
uniform int water_texture_width = 1;
uniform float water_half_width = 1.0;
uniform float wetness : hint_range(0.0, 1.0) = 0.0;
uniform float wetness_reference = 0.00015;   // H0 du contrat : w = 1 - exp(-h / H0)
uniform float rain_density : hint_range(0.0, 1.0) = 0.0;

varying vec3 world_position;

vec3 cell(int station, int lateral) {
    int s = (station % station_cells + station_cells) % station_cells;
    int l = clamp(lateral, 0, lateral_cells - 1);
    return texelFetch(rubber_map, ivec2(s % texture_width, (s / texture_width) * lateral_cells + l), 0).rgb;
}

// Profondeur d'eau (m) d'une cellule : l'octet vaut 255 * sqrt(h / 5 mm).
float water_cell(int station, int lateral) {
    int s = (station % water_station_cells + water_station_cells) % water_station_cells;
    int l = clamp(lateral, 0, water_lateral_cells - 1);
    float v = texelFetch(water_map, ivec2(s % water_texture_width, (s / water_texture_width) * water_lateral_cells + l), 0).r;
    return 0.005 * v * v;
}

float noise(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

// Gradient de hauteur d'ondulations : une goutte par case de 25 cm, anneau qui s'étend puis s'éteint.
vec2 ripple_gradient(vec2 p, float time, float density) {
    vec2 grad = vec2(0.0);
    vec2 id = floor(p);
    for (int j = -1; j <= 1; j++) {
        for (int i = -1; i <= 1; i++) {
            vec2 c = id + vec2(float(i), float(j));
            float h1 = noise(c);
            float h2 = noise(c + 17.3);
            float h3 = noise(c + 41.7);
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

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    if (abs(UV.y) > max(has_rubber ? half_width : 0.0, has_water ? water_half_width : 0.0)) discard;

    float rubber_alpha = 0.0, marbles_alpha = 0.0, debris_alpha = 0.0, under_alpha = 0.0, base_alpha = 0.0;
    vec3 under_color = vec3(0.035), debris_color = vec3(0.19, 0.17, 0.14);
    if (has_rubber && abs(UV.y) <= half_width) {
        float s = mod(UV.x, road_length) / road_length * float(station_cells);
        float l = (UV.y + half_width) / (2.0 * half_width) * float(lateral_cells - 1);
        int si = int(floor(s));
        int li = int(floor(l));
        vec3 amounts = mix(mix(cell(si, li), cell(si, li + 1), fract(l)),
                           mix(cell(si + 1, li), cell(si + 1, li + 1), fract(l)), fract(s));
        float grains = smoothstep(0.64, 0.88, noise(floor(UV * 75.0)));
        rubber_alpha = 0.55 * amounts.r;
        marbles_alpha = 0.8 * amounts.g * grains;
        float debris_grains = 0.55 + 0.45 * noise(floor(UV * 115.0));
        debris_alpha = 0.7 * amounts.b * debris_grains;
        under_alpha = marbles_alpha + rubber_alpha * (1.0 - marbles_alpha);
        base_alpha = debris_alpha + under_alpha * (1.0 - debris_alpha);
        under_color = mix(vec3(0.035), vec3(0.075), marbles_alpha / max(under_alpha, 0.0001));
        debris_color = mix(vec3(0.19, 0.17, 0.14), vec3(0.31, 0.28, 0.23), noise(floor(UV * 115.0) + 19.0));
    }
    vec3 base_color = mix(under_color, debris_color, debris_alpha / max(base_alpha, 0.0001));
    float base_roughness = mix(mix(mix(0.62, 0.2, wetness), 0.96, marbles_alpha / max(under_alpha, 0.0001)), 0.98, debris_alpha / max(base_alpha, 0.0001));

    // Eau : h interpolée entre les quatre cellules voisines, w = 1 - exp(-h / H0).
    float depth = 0.0;
    if (has_water && abs(UV.y) <= water_half_width) {
        float s = mod(UV.x, road_length) / road_length * float(water_station_cells);
        float l = (UV.y + water_half_width) / (2.0 * water_half_width) * float(water_lateral_cells - 1);
        int si = int(floor(s));
        int li = int(floor(l));
        depth = mix(mix(water_cell(si, li), water_cell(si, li + 1), fract(l)),
                    mix(water_cell(si + 1, li), water_cell(si + 1, li + 1), fract(l)), fract(s));
    }
    float w = depth <= 0.0 ? 0.0 : 1.0 - exp(-depth / wetness_reference);
    float standing = smoothstep(0.0005, 0.0015, depth);   // eau stagnante au-delà de 1 mm
    // Calque d'eau : noircissement (1 - 0,35 w) puis, en eau stagnante, miroir sombre.
    float water_alpha = mix(0.35 * w, 0.72, standing);
    vec3 water_color = vec3(0.012, 0.016, 0.02);
    float alpha = water_alpha + base_alpha * (1.0 - water_alpha);
    if (alpha < 0.002) discard;
    ALPHA = alpha;
    ALBEDO = (water_color * water_alpha + base_color * base_alpha * (1.0 - water_alpha)) / alpha;
    float water_share = water_alpha / alpha;
    ROUGHNESS = mix(base_roughness, mix(mix(base_roughness, 0.05, w), 0.02, standing), water_share);
    SPECULAR = mix(0.5, 0.65, standing);

    if (standing > 0.0 && rain_density > 0.0) {
        vec2 g = ripple_gradient(world_position.xz * 4.0, TIME, rain_density) * (0.1 * standing);
        vec3 bent = vec3(g.x, 0.0, g.y);
        NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(bent, 0.0)).xyz);
    }
}
