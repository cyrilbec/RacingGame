// Bord de piste (clé grass.style = 2 du circuit) : distance au bitume et aux vibreurs lue dans le champ global rg_verge
// (VergeField), bande de terre et de gravillons sans arête franche, herbe usée près de la piste, grandes zones sèches ou
// vertes. Partagé par le sol d'herbe (GrassGround, AcMultilayer) et les brins (GrassBlades) : mêmes variations des deux côtés.
// Fenêtre à taille nulle (autres circuits) : verge_on() est faux et rien ne change.

global uniform sampler2D rg_verge : filter_linear, repeat_disable;
global uniform vec4 rg_verge_window;     // origine X, origine Z, taille (m), distance maximale codée (m)

float vg_hash(vec2 p) {
	vec3 q = fract(p.xyx * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float vg_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(vg_hash(i), vg_hash(i + vec2(1.0, 0.0)), f.x),
		mix(vg_hash(i + vec2(0.0, 1.0)), vg_hash(i + vec2(1.0)), f.x), f.y);
}

float vg_fbm(vec2 p) {
	float s = 0.0;
	float a = 0.5;
	for (int i = 0; i < 3; i++) {
		s += a * vg_noise(p);
		p = vec2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + 17.1;
		a *= 0.5;
	}
	return s / 0.875;
}

bool verge_on() {
	return rg_verge_window.z > 0.0;
}

// Distance (m) au bitume ou à un vibreur ; grande hors de la fenêtre.
float verge_distance(vec2 world) {
	vec2 uv = (world - rg_verge_window.xy) / rg_verge_window.z;
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return 99.0;
	return textureLod(rg_verge, uv, 0.0).r * rg_verge_window.w;
}

// Poids de la bande de terre (1 : terre, 0 : herbe). Le seuil varie par bruit : la bande ondule et s'effiloche en plaques.
float verge_soil(vec2 world, float d) {
	if (d > 2.4) return 0.0;
	float reach = 0.2 + 0.75 * vg_noise(world * 0.8 + 5.0) + 0.3 * vg_noise(world * 3.7);
	return 1.0 - smoothstep(reach * 0.3, reach * 1.2 + 0.12, d);
}

// Usure de l'herbe : 0 près de la piste, 1 au-delà de quelques mètres.
float verge_wear(float d, vec2 world) {
	return smoothstep(0.3, 2.2 + 3.0 * vg_noise(world * 0.8), d);
}

// Grandes zones sèches (paille) et vertes (grasses), de quelques dizaines à quelques mètres, et touffes.
vec3 verge_macro(vec3 base, vec2 world) {
	float wide = vg_fbm(world * 0.035);
	float patches = vg_noise(world * 0.22 + 31.0) * 0.65 + vg_noise(world * 0.51 + 7.0) * 0.35;
	float dry = smoothstep(0.46, 0.66, wide * 0.7 + patches * 0.3);
	float lush = smoothstep(0.46, 0.66, (1.0 - wide) * 0.7 + (1.0 - patches) * 0.3);
	float luma = dot(base, vec3(0.299, 0.587, 0.114));
	vec3 col = mix(base, vec3(1.55, 1.2, 0.55) * luma, dry * 0.75);
	col = mix(col, base * vec3(0.7, 1.1, 0.62), lush * 0.7);
	float tufts = vg_noise(world * 2.7 + 5.0) * 0.6 + vg_noise(world * 7.9) * 0.4;
	return col * (0.8 + 0.4 * tufts);
}

// Terre et gravillons : fond brun, grains clairs et sombres, quelques cailloux.
vec3 verge_soil_color(vec2 world) {
	float grain = vg_noise(world * 38.0);
	float fine = vg_noise(world * 120.0);
	vec3 soil = vec3(0.26, 0.2, 0.14) * (0.62 + 0.7 * grain) * (0.8 + 0.4 * fine);
	float pebble = smoothstep(0.7, 0.85, vg_noise(world * 62.0 + 3.0));
	soil = mix(soil, vec3(0.5, 0.46, 0.4) * (0.7 + 0.5 * fine), pebble * 0.65);
	return soil;
}

// Sol d'herbe : macro-variations, usure puis bande de terre. Retourne la teinte ; soil reçoit le poids de terre.
vec3 verge_ground(vec3 grass, vec2 world, out float soil) {
	float d = verge_distance(world);
	vec3 col = verge_macro(grass, world);
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(1.4, 1.15, 0.6) * luma * 0.95, col, verge_wear(d, world) * 0.5 + 0.5);
	soil = verge_soil(world, d);
	if (soil > 0.0) col = mix(col, verge_soil_color(world), soil * 0.95);
	return col;
}
