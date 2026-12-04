shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded, shadows_disabled;

// Water on the windscreen, drawn as the material overlay of the glass mesh. The drops come from a height map (WindscreenDrops.gdshader,
// SubViewport) whose slope refracts the screen; the film is a thickness texture (um) that blurs the scene.

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform mat4 model_from_mesh = mat4(1.0);
uniform vec3 glass_origin = vec3(0.0);
uniform vec3 glass_x = vec3(1.0, 0.0, 0.0);
uniform vec3 glass_y = vec3(0.0, 1.0, 0.0);
uniform vec2 glass_size = vec2(1.0);   // m
uniform sampler2D drop_tex : filter_linear, repeat_disable;
uniform sampler2D film_tex : filter_linear, repeat_disable;
uniform vec2 drop_texel = vec2(0.001);       // 1/TexW, 1/TexH
uniform vec2 drop_texel_mm = vec2(1.0);      // 1000*W/TexW, 1000*H/TexH
uniform float refraction = 0.015;
uniform float film_full_um = 40.0;
uniform float film_blur = 2.5;

varying vec3 model_pos;

void vertex() {
	model_pos = (model_from_mesh * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 q = model_pos - glass_origin;
	vec2 uv = vec2(dot(q, glass_x) / glass_size.x, 1.0 - dot(q, glass_y) / glass_size.y);
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) {
		ALPHA = 0.0;
	} else {
		vec2 dm = texture(drop_tex, uv).rg;
		float mask = dm.g;
		float sx = (texture(drop_tex, uv + vec2(drop_texel.x, 0.0)).r - texture(drop_tex, uv - vec2(drop_texel.x, 0.0)).r) / (2.0 * drop_texel_mm.x);
		float sy = (texture(drop_tex, uv - vec2(0.0, drop_texel.y)).r - texture(drop_tex, uv + vec2(0.0, drop_texel.y)).r) / (2.0 * drop_texel_mm.y);
		vec3 n = normalize(vec3(-sx, -sy, 1.0));
		float f = clamp(texture(film_tex, uv).r / film_full_um, 0.0, 1.0);
		vec3 col = textureLod(screen_tex, SCREEN_UV + n.xy * refraction * mask, film_blur * f * (1.0 - mask)).rgb;
		ALBEDO = col * (1.0 - 0.6 * (1.0 - n.z) * mask);   // darker drop rim (total reflection)
		ALPHA = max(mask, 0.6 * f);
	}
}
