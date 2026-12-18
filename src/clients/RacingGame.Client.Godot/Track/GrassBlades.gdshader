shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx, world_vertex_coords;

// Touffes d'herbe en 3D (GrassBlades) : teinte du sol sous la touffe, balancement au vent, éclaircissement avec la
// distance, brins couchés ou arrachés selon le champ rg_grass_damage.
// Une instance = une zone (pavé de zone_meters) : le maillage est le motif de touffes du pavé (GrassBlades.Meshes.cs), triées par rang.
// Le shader pose chaque touffe sur le sol échantillonné de la zone (atlas zone_ground et zone_edges, grille de zone_cells + 1 points
// par côté, interpolée) et la cache hors de l'herbe, sous un vibreur ou si le matériau échantillonné n'est pas celui de ce nœud.
// Maillage : UV = (tirage du brin, position le long du brin), UV2 = demi-largeur latérale du sommet (repère du motif),
// CUSTOM0 = (pied de la touffe dans le motif x, z en m depuis le coin du pavé, rang, tirage de la touffe).

#include "res://Track/GrassCommon.gdshaderinc"
#include "res://Track/Verge.gdshaderinc"
#include "res://Track/Wind.gdshaderinc"

uniform vec3 eye;                                 // caméra principale (valable aussi pendant la passe d'ombre)
uniform float radius = 28.0;                      // m
uniform float density_table[64];                  // GrassInfo.DensityByDistance : densité de 0 à radius (échantillons réguliers), posée par GrassBlades
uniform float density_boost = 1.08;               // PresentationConstants.GrassDensityBoost
uniform vec2 wind = vec2(0.83, 0.55);
uniform bool wake_on = false;                     // souffle des voitures (WindWake)
uniform bool wind_on = false;                    // vent publié (WindGrass) ; sinon balancement d'origine
uniform float grass_varied = 1.0;                // GrassVariation (plan 86) : 0 uniforme, 1 variée (le nom grass_variation est pris par la fonction de GrassCommon)
uniform float density_scale = 1.0;               // réglage de densité de l'herbe (0 à 1), posé par GrassBlades

// Zones (GrassBlades.Zones.cs) : atlas des points de sol des zones, lus point par point (texelFetch) et interpolés ici.
uniform sampler2D zone_ground : filter_nearest, repeat_disable;  // hauteur (m, repère de GrassBlades), UV du sol, distance signée au bord de l'herbe (m, > 0 dedans)
uniform sampler2D zone_edges : filter_nearest, repeat_disable;   // distance signée au vibreur (m, > 0 dessous), matériau de brins (indice)
uniform float zone_meters = 6.0;                 // GrassInfo.ChunkMeters
uniform float zone_cells = 12.0;                 // intervalles par côté de zone (points : zone_cells + 1)
uniform float material_index = 0.0;              // matériau de brins de ce shader (indice de GrassBlades)
uniform float cover_margin = 0.1;                // GrassInfo.CoverMarginMeters : aucune touffe à moins de cette distance d'un vibreur
instance uniform vec4 zone_tile;                 // origine de la zone dans l'atlas (points), cos et sin du quart de tour du motif
instance uniform vec4 zone_variant;              // cos et sin du lacet ajouté aux touffes, décalage du tirage (GrassInfo.ZoneVariants)

varying vec3 blade_color;
varying vec2 blade_cross;   // style 2 : (position en travers du brin, position le long)

void vertex() {
	vec2 local = CUSTOM0.xy;
	vec3 base = (MODEL_MATRIX * vec4(local.x, 0.0, local.y, 1.0)).xyz;
	vec3 offset = VERTEX - base;
	// Pied dans la zone (quart de tour autour du centre, comme la transformation du nœud), puis sol interpolé entre quatre points.
	vec2 rel = local - vec2(zone_meters * 0.5);
	vec2 cell = vec2(zone_meters * 0.5) + vec2(zone_tile.z * rel.x + zone_tile.w * rel.y, -zone_tile.w * rel.x + zone_tile.z * rel.y);
	vec2 g = clamp(cell / zone_meters * zone_cells, vec2(0.0), vec2(zone_cells));
	ivec2 i0 = min(ivec2(g), ivec2(int(zone_cells) - 1));
	vec2 f = g - vec2(i0);
	ivec2 o = ivec2(zone_tile.xy) + i0;
	vec4 s00 = texelFetch(zone_ground, o, 0), s10 = texelFetch(zone_ground, o + ivec2(1, 0), 0);
	vec4 s01 = texelFetch(zone_ground, o + ivec2(0, 1), 0), s11 = texelFetch(zone_ground, o + ivec2(1, 1), 0);
	vec4 e00 = texelFetch(zone_edges, o, 0), e10 = texelFetch(zone_edges, o + ivec2(1, 0), 0);
	vec4 e01 = texelFetch(zone_edges, o + ivec2(0, 1), 0), e11 = texelFetch(zone_edges, o + ivec2(1, 1), 0);
	vec4 ground_at = mix(mix(s00, s10, f.x), mix(s01, s11, f.x), f.y);
	float kerb = mix(mix(e00.x, e10.x, f.x), mix(e01.x, e11.x, f.x), f.y);
	float nearest = f.y < 0.5 ? (f.x < 0.5 ? e00.y : e10.y) : (f.x < 0.5 ? e01.y : e11.y);
	float present = step(0.0, ground_at.w) * step(kerb, -cover_margin) * step(abs(nearest - material_index), 0.5);
	vec3 root = (MODEL_MATRIX * vec4(local.x, ground_at.x, local.y, 1.0)).xyz;
	vec2 turn = zone_variant.xy;
	offset.xz = vec2(turn.x * offset.x + turn.y * offset.z, -turn.y * offset.x + turn.x * offset.z);
	vec2 at = root.xz;
	float rank = CUSTOM0.z;
	float seed = fract(CUSTOM0.w + zone_variant.z);
	float along = UV.y;

	// Éclaircissement : les touffes de rang élevé s'effacent avec la distance, les survivantes s'élargissent.
	float d = distance(at, eye.xz);
	float table_at = clamp(d / radius, 0.0, 1.0) * 63.0;
	int table_low = min(int(table_at), 63);
	float density = mix(density_table[table_low], density_table[min(table_low + 1, 63)], table_at - float(table_low));
	float keep = clamp((density * density_boost * density_scale - rank) / 0.08, 0.0, 1.0);
	float fade = 1.0 - smoothstep(radius * 0.72, radius, d);
	vec3 lateral = mat3(MODEL_MATRIX) * vec3(UV2.x, 0.0, UV2.y);
	lateral.xz = vec2(turn.x * lateral.x + turn.y * lateral.z, -turn.y * lateral.x + turn.x * lateral.z);
	offset += lateral * (1.0 / sqrt(density) - 1.0);

	vec4 damage = grass_damage(at);
	float uprooted = smoothstep(0.1, 0.55 + 0.4 * seed, grass_bare(damage.y, at));
	float size = present * keep * fade * (1.0 - uprooted);
	offset.y *= 0.65 + 0.7 * grass_noise(at * 0.9 + 3.0);
	if (verge_on()) {
		// Bord de piste : aucune touffe dans la bande de terre (effilochée par le tirage de la touffe), herbe rase et usée à côté.
		float d = verge_distance(at);
		float soil = verge_soil(at, d);
		size *= 1.0 - smoothstep(seed * 0.5 + 0.1, seed * 0.5 + 0.55, soil);
		size *= step(0.12, d);
		offset.y *= mix(0.4, 1.0, verge_wear(d, at));
		// Grandes plages : touffes plus hautes dans les zones vertes, plus rases dans les zones sèches.
		offset.y *= 0.8 + 0.5 * vg_noise(at * 0.12 + 11.0);
	}
	float gv1 = gv_noise(at * 0.05);
	offset.y *= mix(1.0, 0.75 + 0.5 * gv1, grass_varied);
	offset *= size;

	// Couché dans le sens du passage, sinon balancé par les rafales.
	float lay = damage.x * (0.8 + 0.2 * seed);
	vec2 dir = damage.zw / max(length(damage.zw), 1e-3);
	float height = max(offset.y, 0.0);
	offset.xz += dir * height * lay * 0.95;
	offset.y = mix(offset.y, offset.y * 0.12 + 0.004 * size, lay);
	if (wind_on) {
		// Contrat-shader.md : (y/h)^2 q (0,02 + 0,10 r) (0,6 + 0,4 sin(2 pi 1,8 t + phi)) le long du vent publié.
		vec3 foot = vec3(at.x, root.y, at.y);
		float q = clamp(rg_wind.z, 0.0, 1.0);
		float sway = q * (0.02 + 0.10 * rgw_r(foot)) * (0.6 + 0.4 * sin(TAU * 1.8 * TIME + rgw_phase(foot)));
		offset.xz += rg_wind.xy * sway * along * along * (1.0 - lay) * size;
	} else {
		float gust = grass_noise(at * 0.13 - wind * TIME * 0.8);
		float flutter = sin(TIME * (2.6 + seed * 1.7) + seed * 40.0 + dot(at, wind) * 1.3);
		offset.xz += wind * (gust * gust * 0.04 + flutter * 0.006) * along * along * (1.0 - lay)
			* (1.0 - 0.6 * rg_offroad_wetness) * size;
	}
	// Souffle des voitures (contrat-souffle.md) : poids (y/h)^2, pieds à moins de 60 m de la caméra.
	if (wake_on && rg_wake_count > 0 && d < 60.0) offset += rgw_wake(vec3(at.x, root.y, at.y), along * along, TIME) * size;
	VERTEX = root + offset;
	NORMAL.xz = vec2(turn.x * NORMAL.x + turn.y * NORMAL.z, -turn.y * NORMAL.x + turn.x * NORMAL.z);
	NORMAL = normalize(vec3(NORMAL.x * 0.45, 1.0, NORMAL.z * 0.45));

	vec3 ground = grass_variation(grass_base_lod(ground_at.yz, at, 4.0), at);
	if (verge_on()) {
		ground = verge_macro(grass_base_lod(ground_at.yz, at, 4.0), at);
		float luma_ground = dot(ground, vec3(0.299, 0.587, 0.114));
		ground = mix(vec3(1.4, 1.15, 0.6) * luma_ground * 0.95, ground, verge_wear(verge_distance(at), at) * 0.5 + 0.5);
	}
	blade_cross = vec2(abs(COLOR.r * 2.0 - 1.0), along);
	float luma = dot(ground, vec3(0.299, 0.587, 0.114));
	vec3 tip = ground * (1.2 + 0.25 * seed);
	// Quelques brins secs, tirés brin par brin : une touffe entière paille ressortirait en tache blanche au soleil.
	tip = mix(tip, vec3(1.35, 1.15, 0.65) * min(luma, 0.22), step(0.88, fract(seed * 7.31 + UV.x * 3.17)));
	vec3 col = mix(ground * 0.85, tip, along) * (0.9 + 0.2 * UV.x);
	col *= min(1.0, 0.3 / max(dot(col, vec3(0.299, 0.587, 0.114)), 1e-3));            // plafond de luminance
	// Variation (plan 86) : teinte vers le paille par plages de 20 m, éclat par touffes de 2,5 m ; grass_varied = 0 : inchangé.
	col = mix(col, mix(col, vec3(0.62, 0.55, 0.30), 0.35 * gv1) * (0.85 + 0.3 * gv_noise(at * 0.4)), grass_varied);
	blade_color = max(color_tone * grass_season(mix(col, col * vec3(0.78, 0.72, 0.52), lay)), vec3(0.0));
}

void fragment() {
	// Les deux faces d'un brin s'éclairent comme le sol : on annule l'inversion de normale des faces arrière.
	if (!FRONT_FACING) NORMAL = -NORMAL;
	float wet = rg_offroad_wetness;
	vec3 albedo = blade_color;
	if (verge_on()) {
		// Brin texturé : nervure centrale plus claire, bords plus sombres, pied sombre, pointe qui sèche.
		float rib = 1.0 - smoothstep(0.0, 0.45, blade_cross.x);
		albedo *= (0.78 + 0.3 * rib) * (0.65 + 0.35 * smoothstep(0.0, 0.5, blade_cross.y));
		albedo = mix(albedo, albedo * vec3(1.25, 1.1, 0.7), smoothstep(0.6, 1.0, blade_cross.y) * 0.5);
	}
	ALBEDO = wet_ground(albedo, wet);
	ROUGHNESS = mix(0.8, 0.35, wet);
	SPECULAR = 0.15 + 0.2 * wet;
	BACKLIGHT = ALBEDO * 0.4;
}
