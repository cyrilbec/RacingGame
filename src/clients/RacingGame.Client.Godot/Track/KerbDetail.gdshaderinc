// Détail de vibreur (prompt 08) : relief de peinture, usure par la gomme (béton gris), appelé entre asphalt_detail et
// road_state_apply. Nécessite RoadState.gdshaderinc et AsphaltDetail.gdshaderinc (bruit de valeur).

const float KERB_PAINT_HEIGHT = 0.002;   // m : relief de 2 mm
const float KERB_CONCRETE_ALBEDO = 0.32;
const float KERB_CONCRETE_ROUGH = 0.85;

// Remplace la peinture par du béton là où la gomme l'a usée ; renvoie la normale (espace vue) avec bord de bande en relief.
void kerb_detail(vec2 so, vec3 vertex, inout vec3 albedo, inout float roughness, inout vec3 normal_view) {
	// Épaisseur de peinture : luminance de la peinture (rouge, blanc, vert) normalisée ; relief par dérivées d'écran.
	float p = smoothstep(0.045, 0.6, asphalt_luma(albedo));
	float h = KERB_PAINT_HEIGHT * p;
	vec3 dpx = dFdx(vertex);
	vec3 dpy = dFdy(vertex);
	vec3 n = normalize(normal_view);
	vec3 r1 = cross(dpy, n);
	vec3 r2 = cross(n, dpx);
	float det = dot(dpx, r1);
	vec3 surf_grad = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
	normal_view = normalize(abs(det) * n - surf_grad);

	// Usure : masque de bruit seuillé par la gomme ; le béton gris apparaît sous la peinture.
	float u = clamp(road_rubber(so).r * 1.5, 0.0, 1.0);
	float m = step(1.0 - 0.6 * u, asphalt_value_noise(so * vec2(6.0, 12.0)));
	albedo = mix(albedo, vec3(KERB_CONCRETE_ALBEDO), m);
	roughness = mix(roughness, KERB_CONCRETE_ROUGH, m);
}
