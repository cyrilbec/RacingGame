shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;

varying float camera_distance;
void vertex() {
    camera_distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
}
void fragment() {
    float grooves = pow(abs(sin(UV.x * 3.0 * 3.14159265)), 12.0);
    float edge = smoothstep(0.0, 0.08, UV.x) * (1.0 - smoothstep(0.92, 1.0, UV.x));
    ALBEDO = vec3(0.025);
    ALPHA = COLOR.a * (1.0 - 0.18 * grooves) * edge * (1.0 - smoothstep(150.0, 200.0, camera_distance));
    ROUGHNESS = 0.7;
}
