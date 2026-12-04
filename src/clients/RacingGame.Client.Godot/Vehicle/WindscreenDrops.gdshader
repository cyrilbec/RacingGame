shader_type canvas_item;
render_mode blend_disabled, unshaded;

// Height map of the drops on the windscreen: one quad per drop (MultiMeshInstance2D, custom data x = radius in mm), spherical cap
// of contact angle 60 degrees. R: height (mm), G: mask. Drawn into a SubViewport (WindscreenGlass.gdshader reads it).

uniform float inv_sin_contact = 1.1547005;   // 1/sin(60°)
uniform float cot_contact = 0.5773503;       // cot(60°)
varying float a_mm;

void vertex() {
	a_mm = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec2 d = (UV - 0.5) * 2.0;
	float r2 = dot(d, d);
	if (r2 > 1.0) {
		discard;
	}
	COLOR = vec4((sqrt(inv_sin_contact * inv_sin_contact - r2) - cot_contact) * a_mm, 1.0, 0.0, 1.0);  // R height (mm), G mask
}
