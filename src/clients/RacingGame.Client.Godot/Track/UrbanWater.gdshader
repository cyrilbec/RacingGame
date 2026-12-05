shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Eau de ville (StageMaterials.ApplyWater, clé water de materials_look.json) : mer et marina, piscine, bassin de fontaine.
// Opaque : la profondeur vient de la teinte (fonds en plages, vue rasante), les reflets du ciel, des sondes et du SSR
// viennent de la faible rugosité. Vagues : bruit à gradient analytique, projeté en monde XZ ; chaque octave s'efface
// quand sa longueur d'onde approche le pixel (pas de scintillement au loin, la rugosité monte à la place).

uniform vec3 deep_color : source_color = vec3(0.015, 0.075, 0.11);
uniform vec3 shallow_color : source_color = vec3(0.05, 0.22, 0.25);
uniform float wave_length = 7.0;      // m, plus grande octave
uniform float wave_slope = 0.16;      // pente de chaque octave
uniform float wave_speed = 1.0;       // multiplicateur de la célérité
uniform float patch_size = 45.0;      // m, plages de teinte (fonds, risées)
uniform float roughness_value = 0.05;
uniform float foam = 0.0;             // écume d'un bassin agité, 0 à 1

varying vec3 world_position;
varying vec3 world_normal;

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

// Bruit de valeur (x) et son gradient (yz).
vec3 noise_gradient(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	vec2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
	float a = hash(i);
	float b = hash(i + vec2(1.0, 0.0));
	float c = hash(i + vec2(0.0, 1.0));
	float d = hash(i + vec2(1.0, 1.0));
	float k = a - b - c + d;
	return vec3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y,
			du * (vec2(b - a, c - a) + k * u.yx));
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 p = world_position.xz;
	float footprint = max(length(fwidth(p)), 1e-4);
	vec2 slope = vec2(0.0);
	float lost = 0.0;
	float length_m = wave_length;
	float angle = 0.6;
	for (int i = 0; i < 4; i++) {
		vec2 direction = vec2(cos(angle), sin(angle));
		float visible = 1.0 - smoothstep(0.15, 0.55, footprint / length_m);
		if (visible > 0.0) {
			// Célérité d'une onde de gravité : proportionnelle à la racine de la longueur.
			vec2 q = (p - direction * TIME * wave_speed * 0.6 * sqrt(length_m)) / length_m;
			// Crêtes étirées en travers de la direction.
			vec2 local = vec2(dot(q, direction), dot(q, vec2(-direction.y, direction.x)) * 0.55);
			vec2 g = noise_gradient(local + float(i) * 17.3).yz;
			slope += (direction * g.x + vec2(-direction.y, direction.x) * g.y * 0.55) * wave_slope * visible;
		}
		lost += (1.0 - visible) * 0.25;
		length_m *= 0.43;
		angle += 2.1;
	}
	vec3 n = normalize(world_normal + vec3(-slope.x, 0.0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);

	float patches = noise_gradient(p / patch_size).x * 0.65 + noise_gradient(p / (patch_size * 0.23) + 5.1).x * 0.35;
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	// À la verticale on voit le fond (clair par plages), en rasant la masse d'eau sombre sous le reflet.
	vec3 color = mix(deep_color, shallow_color, smoothstep(0.25, 0.8, patches) * (0.35 + 0.65 * facing));
	float froth = 0.0;
	if (foam > 0.0) {
		float cells = noise_gradient(p * 3.1 + vec2(TIME * 1.7, -TIME * 1.3)).x * noise_gradient(p * 5.7 - vec2(TIME * 2.3, TIME * 0.9)).x;
		froth = smoothstep(0.28, 0.6, cells) * foam * (1.0 - smoothstep(0.1, 0.4, footprint));
		color = mix(color, vec3(0.72, 0.78, 0.8), froth);
	}
	ALBEDO = color;
	METALLIC = 0.0;
	SPECULAR = 0.25;                  // F0 = 0,02, celui de l'eau
	ROUGHNESS = mix(roughness_value + lost * 0.2, 0.7, froth);
}
