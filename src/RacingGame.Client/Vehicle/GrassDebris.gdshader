shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

// Débris d'herbe projetés (VehicleTireEmissions) : mottes irrégulières de terre coiffées de gazon, ou lambeaux de brins
// qui tournoient. La physique des particules reste celle du ParticleProcessMaterial ; les émetteurs sont dessinés dans
// l'ordre des indices, pour que le tirage par INSTANCE_ID ne change pas d'une image à l'autre.

uniform bool shred = false;                       // true : lambeau de brin, false : motte
uniform vec3 turf_color : source_color = vec3(0.24, 0.30, 0.12);
global uniform float rg_offroad_wetness;

varying float crown;

vec3 debris_hash(float n) {
	vec3 q = fract(vec3(n) * vec3(0.1031, 0.1030, 0.0973) + vec3(0.11, 0.37, 0.71));
	q += dot(q, q.yxz + 33.33);
	return fract((q.xxy + q.yxx) * q.zyx);
}

vec3 turn(vec3 v, vec3 axis, float angle) {
	return v * cos(angle) + cross(axis, v) * sin(angle) + axis * dot(axis, v) * (1.0 - cos(angle));
}

void vertex() {
	float id = float(INSTANCE_ID);
	crown = 0.0;
	if (shred) {
		vec3 r = debris_hash(id);
		vec3 axis = normalize(r * 2.0 - 1.0 + vec3(0.001));
		float angle = TIME * mix(5.0, 19.0, debris_hash(id + 17.0).x) + r.z * 6.2831853;
		VERTEX = turn(VERTEX, axis, angle);
		NORMAL = turn(NORMAL, axis, angle);
	} else {
		// Tirage lié à la position du sommet : les sommets confondus de la sphère restent soudés.
		vec3 key = floor(VERTEX * 3000.0 + 0.5);
		float bump = debris_hash(dot(key, vec3(1.0, 17.0, 289.0)) * 0.13 + id * 7.0).y;
		crown = step(0.0015, VERTEX.y);
		VERTEX *= 0.55 + 0.9 * bump;
	}
}

void fragment() {
	vec3 col = COLOR.rgb;
	if (shred) {
		float across = abs(UV.x * 2.0 - 1.0);
		float along = UV.y * 2.0 - 1.0;
		if (across > 1.0 - 0.9 * along * along) discard;
		col *= 0.8 + 0.4 * UV.y;
		BACKLIGHT = col * 0.5;
	} else {
		col = mix(col, turf_color, smoothstep(0.35, 0.65, crown));
	}
	float wet = rg_offroad_wetness;
	ALBEDO = col * (1.0 - 0.35 * wet);
	ROUGHNESS = mix(0.95, 0.3, wet);
	SPECULAR = 0.15 + 0.3 * wet;
}
