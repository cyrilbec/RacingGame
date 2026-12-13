// Ciel : atmosphère de Rayleigh et de Mie (paramètres par défaut du PhysicalSkyMaterial de Godot) et nuages
// volumétriques en marche de rayons, pilotés par les uniformes globaux rg_cloud_* de CloudField.cs.
// Les nuages sont calculés à demi-résolution ; la radiance (reflets, ambiance) en reçoit une version à pas réduits.
shader_type sky;
render_mode use_half_res_pass;

global uniform sampler2D rg_cloud_coverage : filter_linear, repeat_enable;
global uniform sampler3D rg_cloud_shape : filter_linear, repeat_enable;  // CloudNoise.cs
global uniform sampler3D rg_cloud_detail : filter_linear, repeat_enable;
global uniform vec4 rg_cloud_params;   // décalage X (m), décalage Z (m), couverture 0..1, altitude de base (m)
global uniform vec3 rg_sun_direction;  // mode date et heure : direction du soleil (Godot) ; zéro en mode Actuel
global uniform vec4 rg_cloud_params_b; // épaisseur (m), densité (sigma), sun_dir.y, réservé
// Nuit (SkyDriver.cs) : zéro en mode Actuel.
global uniform vec3 rg_moon_direction; // direction de la lune (Godot)
global uniform vec3 rg_moon_color;     // couleur de la lune, composante maximale 1
global uniform vec4 rg_moon_params;    // disque (0..1), éclat de surface relatif (pleine lune), visibilité des étoiles, éclairement du ciel relatif
global uniform vec4 rg_night_params;   // part du soleil et de la lune dans l'éclairage des nuages (1, 0 en mode Actuel)
global uniform vec3 rg_cel_x;          // colonnes de la rotation équatorial J2000 vers monde (Godot)
global uniform vec3 rg_cel_y;
global uniform vec3 rg_cel_z;

// Pas par préréglage (RenderQualitySettings) : 0 = pas de nuages (Moyen).
uniform int cloud_steps = 32;
uniform int light_steps = 6;
// Réglages de ressemblance avec le panorama qu'ils remplacent (pas de virage de teinte, exposition inchangée).
// L'énergie de la lumière ne sert pas ici : WeatherLook pilote l'éclat du ciel par BackgroundEnergyMultiplier, comme pour le panorama.
uniform float sky_gain = 0.00466;
uniform float cloud_gain = 1.0;
uniform float ambient_gain = 2.2;
uniform float radiance_gain = 0.5;
uniform float radiance_saturation = 0.5;
uniform float sun_disk_radiance = 1500.0;
// Nuit : étoiles (équatorial J2000, magnitude 0 = 1), lune (albédo équirectangulaire, face visible centrée sur la longitude 0).
uniform sampler2D stars_tex : hint_default_black, filter_linear, repeat_enable;
uniform sampler2D moon_tex : source_color, filter_linear;
uniform float star_gain = 0.01;
uniform float night_glow_gain = 0.15;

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
// Lune : rayon angulaire de 0,26° (disque de 0,52°), albédo moyen du disque, lumière cendrée (part de la pleine lune).
const float MOON_RADIUS = 0.00454;
const float MOON_ALBEDO_MEAN = 0.12;
const float EARTHSHINE = 0.002;
const vec3 NIGHT_GLOW_COLOR = vec3(0.35, 0.5, 1.0);
// Part de l'extinction appliquée au rayon de vue (la lumière garde sigma entier) : adoucit les bords et le grain des pas.
const float VIEW_EXTINCTION = 0.6;
// Périodes (m) des bruits 3D : diviseurs de la période de la couverture (12 000 m), sinon la dérive sauterait en rebouclant.
const float SHAPE_PERIOD = 3000.0;
const float DETAIL_PERIOD = 750.0;
const float EROSION = 0.55;
// Courbure de la couche (rayon de planète réduit, m) : la couche rejoint l'horizon au lieu de s'étirer à l'infini.
const float PLANET_RADIUS = 600000.0;
const float MAX_MARCH = 12000.0;
// Marche adaptative : pas de recherche dans le vide (au plus COARSE_STEP m), pas fins (COARSE_STEP / REFINE) dans le nuage.
const float COARSE_STEP = 160.0;
const float REFINE = 4.0;
// Perspective aérienne (m) : fondu vers l'atmosphère au-delà de HAZE_START.
const float HAZE_START = 4000.0;
const float HAZE_RANGE = 18000.0;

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

// --- Nuit ---------------------------------------------------------------------------------------------------------------------

// Lueur du ciel nocturne : bleu sombre proportionnel à l'éclairement du ciel, éteinte tant que le soleil éclaire le ciel.
vec3 night_glow(vec3 sun_dir) {
	float night = 1.0 - smoothstep(-0.2, -0.05, sun_dir.y);
	return NIGHT_GLOW_COLOR * rg_moon_params.w * night_glow_gain * night;
}

vec3 stars(vec3 dir) {
	if (rg_moon_params.z <= 0.0) {
		return vec3(0.0);
	}
	vec3 eq = vec3(dot(rg_cel_x, dir), dot(rg_cel_y, dir), dot(rg_cel_z, dir));
	vec2 uv = vec2(fract(1.0 - atan(eq.y, eq.x) / (2.0 * PI)), 0.5 - asin(clamp(eq.z, -1.0, 1.0)) / PI);
	return textureLod(stars_tex, uv, 0.0).rgb * star_gain * rg_moon_params.z * smoothstep(-0.02, 0.02, dir.y);
}

// Disque lunaire : sphère éclairée par le soleil (la phase en découle), orientée par le zénith, lumière cendrée sur la partie sombre.
vec3 moon_disk(vec3 dir, vec3 sun_dir) {
	float disc = rg_moon_params.x;
	vec3 m = rg_moon_direction;
	if (disc <= 0.0 || dot(m, m) < 0.5 || dot(dir, m) < 0.99) {
		return vec3(0.0);
	}
	vec3 up = UP - m * dot(UP, m);
	up = dot(up, up) > 1e-6 ? normalize(up) : vec3(0.0, 0.0, -1.0);
	vec3 right = cross(m, up);
	vec2 p = vec2(dot(dir, right), dot(dir, up)) / MOON_RADIUS;
	float d = length(p);
	if (d >= 1.0) {
		return vec3(0.0);
	}
	float nz = sqrt(1.0 - d * d);
	vec3 n = right * p.x + up * p.y - m * nz;
	float lit = smoothstep(-0.03, 0.1, dot(n, sun_dir));
	vec2 uv = vec2(0.5 + atan(p.x, nz) / (2.0 * PI), 0.5 - asin(clamp(p.y, -1.0, 1.0)) / PI);
	vec3 albedo = textureLod(moon_tex, uv, 0.0).rgb / MOON_ALBEDO_MEAN;
	float edge = 1.0 - smoothstep(0.93, 1.0, d);
	return albedo * rg_moon_color * (lit + EARTHSHINE) * edge * disc * rg_moon_params.y * sun_disk_radiance;
}

// Lumière des nuages : le soleil et la lune se somment ; la direction est celle de l'astre dominant. Mode Actuel : soleil seul.
void cloud_light(vec3 sun_dir, vec3 sun_radiance, out vec3 dir, out vec3 radiance) {
	vec3 sun_term = sun_radiance * rg_night_params.x;
	vec3 moon_term = vec3(0.0);
	float w = 0.0;
	if (rg_night_params.y > 0.0 && dot(rg_moon_direction, rg_moon_direction) > 0.5) {
		moon_term = rg_moon_color * LIGHT_ENERGY * rg_night_params.y;
		float ls = dot(sun_term, vec3(0.2126, 0.7152, 0.0722));
		float lm = dot(moon_term, vec3(0.2126, 0.7152, 0.0722));
		w = lm / max(ls + lm, 1e-9);
	}
	dir = w > 0.0 ? normalize(mix(sun_dir, normalize(rg_moon_direction), w)) : sun_dir;
	radiance = sun_term + moon_term;
}

// --- Nuages -------------------------------------------------------------------------------------------------------------------

// d = clamp((cov - (1 - couverture)) / max(couverture, 0,05), 0, 1) place les nuages en plan (les ombres de nuages utilisent ce même d).
// Le bruit 3D de forme les sculpte dans ce cadre (base plate, sommet plus haut au coeur), le détail érode les bords : filaments à la
// base, boules au sommet. altitude : hauteur au-dessus de la couche courbe.
float cloud_density(vec3 p, float altitude, float detail_weight) {
	float u = (altitude - rg_cloud_params.w) / rg_cloud_params_b.x;
	if (u <= 0.0 || u >= 1.0) {
		return 0.0;
	}
	float coverage = rg_cloud_params.z;
	float cov = textureLod(rg_cloud_coverage, (p.xz + rg_cloud_params.xy) / 12000.0, 0.0).r;
	float d = clamp((cov - (1.0 - coverage)) / max(coverage, 0.05), 0.0, 1.0);
	if (d <= 0.0) {
		return 0.0;
	}
	float top = mix(0.22, 0.7, smoothstep(0.0, 1.0, d)) + 0.3 * smoothstep(0.6, 1.0, coverage);
	float profile = smoothstep(0.0, 0.07, u) * (1.0 - smoothstep(top * 0.4, top, u));
	// Ciel chargé : la couche se referme.
	float local = clamp(d * (1.6 + smoothstep(0.6, 1.0, coverage)), 0.0, 1.0) * profile;
	vec3 q = vec3(p.x + rg_cloud_params.x, altitude, p.z + rg_cloud_params.y);
	float density = clamp((textureLod(rg_cloud_shape, q / SHAPE_PERIOD, 0.0).r - (1.0 - local)) * 2.0, 0.0, 1.0);
	if (density <= 0.0) {
		return 0.0;
	}
	if (detail_weight > 0.0) {
		float detail = textureLod(rg_cloud_detail, q / DETAIL_PERIOD, 0.0).r;
		float erosion = mix(detail, 1.0 - detail, clamp(u * 4.0, 0.0, 1.0)) * EROSION * detail_weight;
		density = clamp((density - erosion) / (1.0 - erosion), 0.0, 1.0);
	}
	return density * mix(0.6, 1.0, u);
}

// Distance le long du rayon jusqu'à l'altitude h de la couche courbe (altitude(t) = y + dir.y t + a t²).
float layer_distance(float y, float dir_y, float a, float h) {
	float rise = max(h - y, 0.0);
	return 2.0 * rise / max(dir_y + sqrt(dir_y * dir_y + 4.0 * a * rise), 1e-6);
}

// Retourne (lumière diffusée vers l'oeil, opacité). Ambiance : couleur du ciel au zénith.
vec4 cloud_march(vec3 origin, vec3 dir, vec3 sun_dir, vec3 sun_radiance, vec3 ambient, int steps, int lsteps, vec2 coords) {
	float base = rg_cloud_params.w;
	float thickness = rg_cloud_params_b.x;
	float sigma = rg_cloud_params_b.y;
	if (dir.y < 0.0 || origin.y >= base + thickness || steps <= 0) {
		return vec4(0.0);
	}
	float a = max(1.0 - dir.y * dir.y, 0.0) / (2.0 * PLANET_RADIUS);
	float t0 = layer_distance(origin.y, dir.y, a, base);
	float t1 = layer_distance(origin.y, dir.y, a, base + thickness);
	float march = min(t1 - t0, MAX_MARCH);
	float coarse = min(march / float(steps) * 2.0, COARSE_STEP);
	float fine_step = coarse / REFINE;
	// Décalage du départ par un bruit blanc par texel du ciel : grain fin, sans motif.
	vec3 h3 = fract(vec3(floor(coords * vec2(8192.0, 4096.0)).xyx) * 0.1031);
	h3 += dot(h3, h3.yzx + 33.33);
	float jitter = fract((h3.x + h3.y) * h3.z);

	float cos_theta = dot(dir, sun_dir);
	// Diffusion multiple approchée par trois octaves : chacune plus faible, moins directionnelle et moins atténuée.
	vec3 phase;
	float g = 1.0;
	for (int k = 0; k < 3; k++) {
		phase[k] = mix(henyey_greenstein(cos_theta, -0.25 * g), henyey_greenstein(cos_theta, 0.65 * g), 0.6) * 4.0 * PI;
		g *= 0.5;
	}
	// Pas de lumière croissants (chacun double du précédent) sur la moitié de l'épaisseur.
	float light_step = thickness * 0.5 / (exp2(float(max(lsteps, 1))) - 1.0);
	// Poudre : bords sombres face au soleil, absents à contre-jour.
	float powder_weight = 0.6 * (1.0 - clamp(cos_theta, 0.0, 1.0));

	float transmittance = 1.0;
	vec3 scattered = vec3(0.0);
	float depth_sum = 0.0;
	float t = t0 + coarse * jitter;
	float end_t = t0 + march;
	int empty = int(REFINE); // échantillons vides de suite ; à partir de REFINE, recherche à grands pas
	// Budget : la recherche, puis le raffinement des nuages traversés.
	for (int i = 0; i < steps * 5 && t < end_t; i++) {
		vec3 p = origin + dir * t;
		float altitude = p.y + a * t * t;
		bool searching = empty >= int(REFINE);
		// En recherche, la forme sans érosion (surensemble du nuage érodé) suffit. Au loin, le détail est plus fin que les pas : il s'efface.
		float d = cloud_density(p, altitude, searching ? 0.0 : 1.0 - smoothstep(5000.0, 14000.0, t));
		if (searching && d > 0.0) {
			// Nuage touché : revenir d'un grand pas et avancer finement.
			t = max(t - coarse + fine_step * jitter, t0);
			empty = 0;
			continue;
		}
		if (d > 0.002) {
			empty = 0;
			float optical = 0.0;
			float travelled = 0.0;
			float len = light_step;
			for (int j = 0; j < lsteps; j++) {
				vec3 offset = sun_dir * (travelled + len * 0.5);
				optical += cloud_density(p + offset, altitude + offset.y, j < 2 ? 1.0 : 0.0) * len;
				travelled += len;
				len *= 2.0;
			}
			float tau = sigma * optical;
			float sun = phase.x * exp(-tau) + 0.5 * phase.y * exp(-0.3 * tau) + 0.25 * phase.z * exp(-0.09 * tau);
			float powder = 1.0 - exp(-4.0 * d);
			float u = clamp((altitude - base) / thickness, 0.0, 1.0);
			vec3 light = sun_radiance * sun * mix(1.0, powder, powder_weight) + ambient * ambient_gain * mix(0.35, 1.0, u);
			float absorb = 1.0 - exp(-sigma * VIEW_EXTINCTION * d * fine_step);
			scattered += transmittance * absorb * light;
			depth_sum += transmittance * absorb * t;
			transmittance *= 1.0 - absorb;
			if (transmittance < 0.01) {
				break;
			}
		} else {
			empty++;
		}
		t += empty >= int(REFINE) ? coarse : fine_step;
	}
	float alpha = 1.0 - transmittance;
	// Perspective aérienne : les nuages lointains se fondent dans l'atmosphère.
	float depth = alpha > 0.0 ? depth_sum / alpha : t0;
	float fade = exp(-max(depth - HAZE_START, 0.0) / HAZE_RANGE) * smoothstep(0.0, 0.03, dir.y);
	return vec4(scattered * fade * cloud_gain, alpha * fade);
}

void sky() {
	vec3 sun_dir = dot(rg_sun_direction, rg_sun_direction) > 0.5 ? normalize(rg_sun_direction) : normalize(LIGHT0_DIRECTION);
	vec3 sun_radiance = LIGHT0_COLOR * LIGHT_ENERGY;
	vec3 cloud_dir;
	vec3 cloud_radiance;
	cloud_light(sun_dir, sun_radiance, cloud_dir, cloud_radiance);

	if (AT_HALF_RES_PASS) {
		vec3 ambient = atmosphere(vec3(0.0, 1.0, 0.0), sun_dir, LIGHT0_COLOR, false, 0.0) + night_glow(sun_dir);
		vec4 c = cloud_march(POSITION, EYEDIR, cloud_dir, cloud_radiance, ambient, cloud_steps, light_steps, SKY_COORDS);
		COLOR = c.rgb;
		ALPHA = c.a;
	} else {
		// Pas de disque dans la radiance : le soleil y serait compté deux fois (DirectionalLight3D et ambiance).
		vec3 sky_color = atmosphere(EYEDIR, sun_dir, LIGHT0_COLOR, LIGHT0_ENABLED && !AT_CUBEMAP_PASS, LIGHT0_SIZE) + night_glow(sun_dir);
		if (!AT_CUBEMAP_PASS) {
			// Étoiles et lune : seulement dans le fond (la radiance les recevrait deux fois avec la lumière « Moon »).
			sky_color += stars(EYEDIR) + moon_disk(EYEDIR, sun_dir);
		}
		if (AT_CUBEMAP_PASS) {
			vec3 ambient = atmosphere(vec3(0.0, 1.0, 0.0), sun_dir, LIGHT0_COLOR, false, 0.0) + night_glow(sun_dir);
			// Radiance : pas réduits (la basse résolution et le flou GGX masquent la différence).
			vec4 c = cloud_march(POSITION, EYEDIR, cloud_dir, cloud_radiance, ambient, cloud_steps > 0 ? max(cloud_steps / 4, 8) : 0, max(light_steps / 3, 2), SKY_COORDS);
			vec3 radiance = sky_color * (1.0 - c.a) + c.rgb;
			// Ambiance et reflets : plus neutres et moins vifs que le fond, pour garder l'éclairage du panorama remplacé.
			COLOR = mix(vec3(dot(radiance, vec3(0.2126, 0.7152, 0.0722))), radiance, radiance_saturation) * radiance_gain;
		} else {
			vec4 c = HALF_RES_COLOR;
			COLOR = sky_color * (1.0 - c.a) + c.rgb;
		}
	}
}
