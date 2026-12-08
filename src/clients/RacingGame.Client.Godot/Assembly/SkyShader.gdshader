// Ciel : atmosphère de Rayleigh et de Mie (paramètres par défaut du PhysicalSkyMaterial de Godot) et nuages
// volumétriques en marche de rayons, pilotés par les uniformes globaux rg_cloud_* de CloudField.cs.
// Les nuages sont calculés au quart de résolution ; la radiance (reflets, ambiance) en reçoit une version à pas réduits.
shader_type sky;
render_mode use_quarter_res_pass;

global uniform sampler2D rg_cloud_coverage : filter_linear, repeat_enable;
global uniform vec4 rg_cloud_params;   // décalage X (m), décalage Z (m), couverture 0..1, altitude de base (m)
global uniform vec3 rg_sun_direction;  // mode date et heure : direction du soleil (Godot) ; zéro en mode Actuel
global uniform vec4 rg_cloud_params_b; // épaisseur (m), densité (sigma), sun_dir.y, réservé

// Pas par préréglage (RenderQualitySettings) : 0 = pas de nuages (Moyen).
uniform int cloud_steps = 32;
uniform int light_steps = 6;
// Réglages de ressemblance avec le panorama qu'ils remplacent (pas de virage de teinte, exposition inchangée).
// L'énergie de la lumière ne sert pas ici : WeatherLook pilote l'éclat du ciel par BackgroundEnergyMultiplier, comme pour le panorama.
uniform float sky_gain = 0.00466;
uniform float cloud_gain = 1.25;
uniform float ambient_gain = 2.2;
uniform float radiance_gain = 0.5;
uniform float radiance_saturation = 0.5;
uniform float sun_disk_radiance = 1500.0;

// Atmosphère : valeurs par défaut du PhysicalSkyMaterial.
const float RAYLEIGH = 1.0; // 2,0 pour le PhysicalSkyMaterial : réduit pour retrouver le bleu profond du panorama remplacé
const vec3 RAYLEIGH_COLOR = vec3(0.26, 0.41, 0.58);
const float MIE = 0.005;
const float MIE_ECCENTRICITY = 0.8;
const vec3 MIE_COLOR = vec3(0.69, 0.729, 0.812);
const float TURBIDITY = 10.0;
const float LIGHT_ENERGY = 1.4;
const float SUN_ENERGY = 1000.0;
const float RAYLEIGH_ZENITH = 8.4e3;
const float MIE_ZENITH = 1.25e3;
const vec3 UP = vec3(0.0, 1.0, 0.0);
// Part de l'extinction appliquée au rayon de vue (la lumière garde sigma entier) : adoucit les bords et le grain des pas.
const float VIEW_EXTINCTION = 0.4;
// Dôme des nuages (fractions de l'épaisseur) : sommet = base + hauteur * demi-ellipse de d, avec des bosses et un sommet adouci.
const float DOME_BASE = 0.08;
const float DOME_HEIGHT = 0.5;
const float DOME_BUMPS = 0.18;
const float DOME_SOFTNESS = 0.22;
// Le dôme borne le sommet (base + hauteur + bosses = 0,67) : la marche ne parcourt que le bas de la tranche, à pas égaux plus fins.
const float MARCH_TOP = 0.7;

float henyey_greenstein(float cos_theta, float g) {
	float g2 = g * g;
	return 0.0795774715459 * (1.0 - g2) / pow(max(1.0 + g2 - 2.0 * g * cos_theta, 1e-4), 1.5);
}

vec3 atmosphere(vec3 dir, vec3 sun_dir, vec3 light_color, bool with_disk, float disk_size) {
	float zenith_angle = clamp(dot(UP, sun_dir), -1.0, 1.0);
	float sun_energy = max(0.0, 1.0 - exp(-((PI * 0.5) - acos(zenith_angle)))) * SUN_ENERGY * LIGHT_ENERGY;
	float sun_fade = 1.0 - clamp(1.0 - exp(sun_dir.y), 0.0, 1.0);

	float rayleigh_coefficient = RAYLEIGH - (1.0 * (1.0 - sun_fade));
	vec3 rayleigh_beta = rayleigh_coefficient * RAYLEIGH_COLOR * 0.0001;
	vec3 mie_beta = TURBIDITY * MIE * MIE_COLOR * 0.000434;

	float zenith = acos(max(0.0, dot(UP, dir)));
	float optical_mass = 1.0 / (cos(zenith) + 0.15 * pow(max(93.885 - degrees(zenith), 1e-3), -1.253));
	vec3 extinction = exp(-(rayleigh_beta * RAYLEIGH_ZENITH * optical_mass + mie_beta * MIE_ZENITH * optical_mass));

	float cos_theta = dot(dir, sun_dir);
	float rayleigh_phase = (3.0 / (16.0 * PI)) * (1.0 + pow(cos_theta * 0.5 + 0.5, 2.0));
	vec3 beta_r_theta = rayleigh_beta * rayleigh_phase;
	vec3 beta_m_theta = mie_beta * henyey_greenstein(cos_theta, MIE_ECCENTRICITY);

	vec3 scatter = sun_energy * ((beta_r_theta + beta_m_theta) / (rayleigh_beta + mie_beta));
	vec3 lin = pow(scatter * (1.0 - extinction), vec3(1.5));
	lin *= mix(vec3(1.0), pow(scatter * extinction, vec3(0.5)), clamp(pow(1.0 - zenith_angle, 5.0), 0.0, 1.0));

	vec3 l0 = vec3(0.1) * extinction * sun_energy;
	vec3 tex_color = (lin + l0) * 0.04 + vec3(0.0, 0.001, 0.0025) * 0.3;
	// Courbe réglée sur le panorama remplacé (zénith bleu, horizon pâle), au lieu de la courbe du PhysicalSkyMaterial qui le délave.
	vec3 sky = pow(tex_color, vec3(2.0)) * sky_gain;
	if (with_disk) {
		float disk = smoothstep(cos(max(disk_size, 0.012)), cos(max(disk_size, 0.012) * 0.5), cos_theta);
		sky += extinction * disk * light_color * sun_disk_radiance;
	}

	// Sous l'horizon : le sol est caché par le terrain, on fond vers un gris sombre de la teinte de l'horizon.
	float below = smoothstep(0.0, -0.08, dir.y);
	return mix(sky, sky * 0.25, below);
}

// --- Nuages -------------------------------------------------------------------------------------------------------------------

float hash13(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float noise3(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(mix(hash13(i), hash13(i + vec3(1, 0, 0)), f.x), mix(hash13(i + vec3(0, 1, 0)), hash13(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash13(i + vec3(0, 0, 1)), hash13(i + vec3(1, 0, 1)), f.x), mix(hash13(i + vec3(0, 1, 1)), hash13(i + vec3(1, 1, 1)), f.x), f.y),
		f.z);
}

// d = clamp((cov - (1 - couverture)) / max(couverture, 0,05), 0, 1) * profil(h) * detail.
// Pour le ciel seul, le nuage est un dôme : la hauteur du sommet suit la racine de d (profil d'une demi-ellipse), donc nulle sur le bord et
// maximale au coeur ; la hauteur reste de l'ordre de la largeur, sans colonnes verticales. La base reste plate. Les ombres de nuages
// utilisent d sans détail ni dôme.
float cloud_density(vec3 p, bool fine) {
	float base = rg_cloud_params.w;
	float thickness = rg_cloud_params_b.x;
	float u = (p.y - base) / thickness;
	float profile = smoothstep(0.0, 0.15, u) * smoothstep(1.0, 0.6, u);
	if (profile <= 0.0) {
		return 0.0;
	}
	float coverage = rg_cloud_params.z;
	float cov = textureLod(rg_cloud_coverage, (p.xz + rg_cloud_params.xy) / 12000.0, 0.0).r;
	float d = clamp((cov - (1.0 - coverage)) / max(coverage, 0.05), 0.0, 1.0);
	if (d <= 0.0) {
		return 0.0;
	}
	vec3 q = vec3(p.x + rg_cloud_params.x, p.y, p.z + rg_cloud_params.y);
	float n = noise3(q / 150.0);
	if (fine) {
		n = 0.65 * n + 0.35 * noise3(q.zyx / 55.0 + vec3(7.3, 2.1, 5.9));
	}
	float top = DOME_BASE + DOME_HEIGHT * sqrt(d * (2.0 - d)) + (n - 0.5) * DOME_BUMPS;
	float dome = 1.0 - smoothstep(top - DOME_SOFTNESS, top, u);
	float detail = 0.65 + 0.35 * n;
	return d * profile * dome * detail;
}

// Retourne (lumière diffusée vers l'oeil, opacité). Ambiance : couleur du ciel au zénith.
vec4 cloud_march(vec3 origin, vec3 dir, vec3 sun_dir, vec3 sun_radiance, vec3 ambient, int steps, int lsteps, vec2 coords) {
	float base = rg_cloud_params.w;
	float thickness = rg_cloud_params_b.x;
	float sigma = rg_cloud_params_b.y;
	if (dir.y < 0.015 || origin.y >= base + thickness || steps <= 0) {
		return vec4(0.0);
	}
	float t0 = max((base - origin.y) / dir.y, 0.0);
	float t1 = (base + thickness * MARCH_TOP - origin.y) / dir.y;
	float dt = (t1 - t0) / float(steps);
	float jitter = fract(sin(dot(coords, vec2(12.9898, 78.233))) * 43758.5453);
	float t = t0 + dt * jitter;

	float cos_theta = dot(dir, sun_dir);
	float phase = mix(henyey_greenstein(cos_theta, -0.3), henyey_greenstein(cos_theta, 0.6), 0.7) * 4.0 * PI;
	float light_len = thickness * 0.7 / float(max(lsteps, 1));

	float transmittance = 1.0;
	vec3 scattered = vec3(0.0);
	for (int i = 0; i < steps; i++) {
		vec3 p = origin + dir * t;
		float d = cloud_density(p, true);
		if (d > 0.002) {
			float optical = 0.0;
			for (int j = 0; j < lsteps; j++) {
				optical += cloud_density(p + sun_dir * (light_len * (float(j) + 0.5)), false);
			}
			// Diffusion multiple approchée : une part de la lumière traverse les nuages épais bien plus loin que Beer-Lambert seul.
			float tau = sigma * optical * light_len;
			float sun_t = max(exp(-tau), 0.7 * exp(-0.25 * tau));
			float powder = 1.0 - exp(-2.0 * d);
			float u = clamp((p.y - base) / thickness, 0.0, 1.0);
			vec3 light = sun_radiance * sun_t * phase * mix(1.0, powder, 0.7) + ambient * ambient_gain * mix(0.45, 1.0, u);
			float absorb = 1.0 - exp(-sigma * VIEW_EXTINCTION * d * dt);
			scattered += transmittance * absorb * light;
			transmittance *= 1.0 - absorb;
			if (transmittance < 0.01) {
				break;
			}
		}
		t += dt;
	}
	// Fondu vers l'atmosphère près de l'horizon (couche plate, distances énormes).
	float fade = smoothstep(0.015, 0.14, dir.y);
	return vec4(scattered * fade * cloud_gain, (1.0 - transmittance) * fade);
}

void sky() {
	vec3 sun_dir = dot(rg_sun_direction, rg_sun_direction) > 0.5 ? normalize(rg_sun_direction) : normalize(LIGHT0_DIRECTION);
	vec3 sun_radiance = LIGHT0_COLOR * LIGHT_ENERGY;

	if (AT_QUARTER_RES_PASS) {
		vec3 ambient = atmosphere(vec3(0.0, 1.0, 0.0), sun_dir, LIGHT0_COLOR, false, 0.0);
		vec4 c = cloud_march(POSITION, EYEDIR, sun_dir, sun_radiance, ambient, cloud_steps, light_steps, SKY_COORDS);
		COLOR = c.rgb;
		ALPHA = c.a;
	} else {
		// Pas de disque dans la radiance : le soleil y serait compté deux fois (DirectionalLight3D et ambiance).
		vec3 sky_color = atmosphere(EYEDIR, sun_dir, LIGHT0_COLOR, LIGHT0_ENABLED && !AT_CUBEMAP_PASS, LIGHT0_SIZE);
		if (AT_CUBEMAP_PASS) {
			vec3 ambient = atmosphere(vec3(0.0, 1.0, 0.0), sun_dir, LIGHT0_COLOR, false, 0.0);
			// Radiance : pas réduits (la basse résolution et le flou GGX masquent la différence).
			vec4 c = cloud_march(POSITION, EYEDIR, sun_dir, sun_radiance, ambient, cloud_steps > 0 ? max(cloud_steps / 4, 8) : 0, max(light_steps / 3, 2), SKY_COORDS);
			vec3 radiance = sky_color * (1.0 - c.a) + c.rgb;
			// Ambiance et reflets : plus neutres et moins vifs que le fond, pour garder l'éclairage du panorama remplacé.
			COLOR = mix(vec3(dot(radiance, vec3(0.2126, 0.7152, 0.0722))), radiance, radiance_saturation) * radiance_gain;
		} else {
			vec4 c = QUARTER_RES_COLOR;
			COLOR = sky_color * (1.0 - c.a) + c.rgb;
		}
	}
}
