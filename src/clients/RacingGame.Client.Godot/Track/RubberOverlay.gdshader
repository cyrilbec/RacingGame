shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

#include "res://Track/RoadState.gdshaderinc"

// Repli : surcouche alpha de gomme et d'eau, installée seulement quand aucun matériau de route n'applique l'état
// directement (RoadSurface.gdshader, AcMultilayer.gdshader). Les données viennent des uniformes globaux rg_road_*.

varying vec3 world_position;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    float wetness = rg_road_water_look.y;
    if (abs(UV.y) > max(rg_road_flags.x > 0.5 ? rg_road_grid_b.x : 0.0, rg_road_flags.y > 0.5 ? rg_road_water_look.x : 0.0)) discard;

    float rubber_alpha = 0.0, marbles_alpha = 0.0, debris_alpha = 0.0, under_alpha = 0.0, base_alpha = 0.0;
    vec3 under_color = vec3(0.035), debris_color = vec3(0.19, 0.17, 0.14);
    if (rg_road_flags.x > 0.5 && abs(UV.y) <= rg_road_grid_b.x) {
        vec3 amounts = road_rubber(UV);
        float grains = smoothstep(0.64, 0.88, road_noise(floor(UV * 75.0)));
        rubber_alpha = 0.55 * amounts.r;
        marbles_alpha = 0.8 * amounts.g * grains;
        float debris_grains = 0.55 + 0.45 * road_noise(floor(UV * 115.0));
        debris_alpha = 0.7 * amounts.b * debris_grains;
        under_alpha = marbles_alpha + rubber_alpha * (1.0 - marbles_alpha);
        base_alpha = debris_alpha + under_alpha * (1.0 - debris_alpha);
        under_color = mix(vec3(0.035), vec3(0.075), marbles_alpha / max(under_alpha, 0.0001));
        debris_color = mix(vec3(0.19, 0.17, 0.14), vec3(0.31, 0.28, 0.23), road_noise(floor(UV * 115.0) + 19.0));
    }
    vec3 base_color = mix(under_color, debris_color, debris_alpha / max(base_alpha, 0.0001));
    float base_roughness = mix(mix(mix(0.62, 0.2, wetness), 0.96, marbles_alpha / max(under_alpha, 0.0001)), 0.98, debris_alpha / max(base_alpha, 0.0001));

    // Eau : h interpolée entre les quatre cellules voisines, w = 1 - exp(-h / H0).
    float depth = road_water_depth(UV);
    float w = depth <= 0.0 ? 0.0 : 1.0 - exp(-depth / max(rg_road_water_look.z, 1e-6));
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

    if (standing > 0.0 && rg_road_water_look.w > 0.0) {
        vec2 g = road_ripple_gradient(world_position.xz * 4.0, TIME, rg_road_water_look.w) * (0.1 * standing);
        vec3 bent = vec3(g.x, 0.0, g.y);
        NORMAL = normalize(NORMAL + (VIEW_MATRIX * vec4(bent, 0.0)).xyz);
    }
}
