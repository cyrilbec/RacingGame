shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

uniform sampler2D rubber_map : filter_nearest, repeat_disable;
uniform int station_cells = 1;
uniform int lateral_cells = 1;
uniform int texture_width = 1;
uniform float road_length = 1.0;
uniform float half_width = 1.0;
uniform float wetness : hint_range(0.0, 1.0) = 0.0;

vec3 cell(int station, int lateral) {
    int s = (station % station_cells + station_cells) % station_cells;
    int l = clamp(lateral, 0, lateral_cells - 1);
    return texelFetch(rubber_map, ivec2(s % texture_width, (s / texture_width) * lateral_cells + l), 0).rgb;
}

float noise(vec2 p) {
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

void fragment() {
    if (abs(UV.y) > half_width) discard;
    float s = mod(UV.x, road_length) / road_length * float(station_cells);
    float l = (UV.y + half_width) / (2.0 * half_width) * float(lateral_cells - 1);
    int si = int(floor(s));
    int li = int(floor(l));
    vec3 amounts = mix(mix(cell(si, li), cell(si, li + 1), fract(l)),
                       mix(cell(si + 1, li), cell(si + 1, li + 1), fract(l)), fract(s));
    float grains = smoothstep(0.64, 0.88, noise(floor(UV * 75.0)));
    float rubber_alpha = 0.55 * amounts.r;
    float marbles_alpha = 0.8 * amounts.g * grains;
    float debris_grains = 0.55 + 0.45 * noise(floor(UV * 115.0));
    float debris_alpha = 0.7 * amounts.b * debris_grains;
    float under_alpha = marbles_alpha + rubber_alpha * (1.0 - marbles_alpha);
    ALPHA = debris_alpha + under_alpha * (1.0 - debris_alpha);
    vec3 under_color = mix(vec3(0.035), vec3(0.075), marbles_alpha / max(under_alpha, 0.0001));
    vec3 debris_color = mix(vec3(0.19, 0.17, 0.14), vec3(0.31, 0.28, 0.23), noise(floor(UV * 115.0) + 19.0));
    ALBEDO = mix(under_color, debris_color, debris_alpha / max(ALPHA, 0.0001));
    ROUGHNESS = mix(mix(mix(0.62, 0.2, wetness), 0.96, marbles_alpha / max(under_alpha, 0.0001)), 0.98, debris_alpha / max(ALPHA, 0.0001));
}
