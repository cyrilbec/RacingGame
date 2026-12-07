shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

// Oiseaux de BirdField : déformation des ailes (maillages de vol) et de la tête (maillages posés), contrat-rendu.md.
// INSTANCE_CUSTOM : x = phase de battement (0-1), y = amplitude (0-1), z = tête (0-1).
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo_color : source_color = vec4(1.0);
// 0 : posé (tête), 1 : vol (ailes).
uniform int mode = 0;
uniform float shoulder_half_width_m = 0.05;
uniform float half_span_m = 0.3;
uniform float neck_forward_m = 0.1;
uniform float neck_height_m = 0.2;
uniform float head_pitch_down_deg = 40.0;
// Constantes de présentation (PresentationConstants).
uniform float wing_flap_deg = 60.0;
uniform float wing_tip_flap_deg = 25.0;
uniform float wing_tip_lag_rad = 0.9;
uniform float neck_blend_m = 0.03;
uniform float neck_margin_m = 0.02;

vec2 rotate2(vec2 v, float angle) {
	float c = cos(angle), s = sin(angle);
	return vec2(v.x * c - v.y * s, v.x * s + v.y * c);
}

void vertex() {
	float phase = INSTANCE_CUSTOM.x;
	float amp = INSTANCE_CUSTOM.y;
	float head = INSTANCE_CUSTOM.z;
	if (mode == 1) {
		float sx = VERTEX.x < 0.0 ? -1.0 : 1.0;
		float d = abs(VERTEX.x) - shoulder_half_width_m;
		if (d > 0.0) {
			float a = radians(wing_flap_deg) * amp * sin(TAU * phase);
			float mid = (half_span_m - shoulder_half_width_m) * 0.5;
			float angle = a;
			if (d > mid) {
				float a2 = a + radians(wing_tip_flap_deg) * amp * sin(TAU * phase - wing_tip_lag_rad);
				VERTEX.x = sx * (shoulder_half_width_m + mid * cos(a) + (d - mid) * cos(a2));
				VERTEX.y += mid * sin(a) + (d - mid) * sin(a2);
				angle = a2;
			} else {
				VERTEX.x = sx * (shoulder_half_width_m + d * cos(a));
				VERTEX.y += d * sin(a);
			}
			vec2 n = rotate2(vec2(NORMAL.x * sx, NORMAL.y), angle);
			NORMAL = vec3(n.x * sx, n.y, NORMAL.z);
		}
	} else {
		float f = -VERTEX.z;
		if (VERTEX.y > neck_height_m - neck_margin_m) {
			float w = smoothstep(0.0, neck_blend_m, f - neck_forward_m);
			float p = radians(head_pitch_down_deg) * head * w;
			float c = cos(p), s = sin(p);
			float df = f - neck_forward_m, dy = VERTEX.y - neck_height_m;
			VERTEX.z = -(neck_forward_m + df * c + dy * s);
			VERTEX.y = neck_height_m - df * s + dy * c;
			float nf = -NORMAL.z;
			NORMAL = vec3(NORMAL.x, -nf * s + NORMAL.y * c, -(nf * c + NORMAL.y * s));
		}
	}
}

void fragment() {
	vec4 tex = texture(albedo_tex, UV) * albedo_color;
	ALBEDO = tex.rgb;
	ROUGHNESS = 0.85;
	SPECULAR = 0.15;
}
