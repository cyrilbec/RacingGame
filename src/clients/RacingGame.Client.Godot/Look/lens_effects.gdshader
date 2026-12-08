shader_type canvas_item;

// Aberration chromatique radiale : les canaux rouge et bleu s'écartent du centre de +-amount * r2 (r = 0 au centre, 1 au coin).
uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear;
uniform float amount = 0.0015;

void fragment() {
	vec2 d = SCREEN_UV - vec2(0.5);
	float r2 = dot(d, d) / 0.5;
	vec2 shift = d * amount * r2;
	float red = texture(screen_tex, SCREEN_UV + shift).r;
	vec4 mid = texture(screen_tex, SCREEN_UV);
	float blue = texture(screen_tex, SCREEN_UV - shift).b;
	COLOR = vec4(red, mid.g, blue, 1.0);
}
