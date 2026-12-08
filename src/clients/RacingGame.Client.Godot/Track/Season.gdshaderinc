// Saisons des arbres (plan 91, contrat-contenu-saisons.md) : feuillage gardé, palette d'automne, pousse et floraison par essence.
// Uniformes posés par VegetationField.ApplySeason sur le matériau de chaque essence ; season_on = faux (mode 0, F+22 coupé, bois, mousse) : rendu d'origine.
// h = hachage de la position de l'arbre (0 à 1) : Leaf' = clamp(Leaf + 0,15 (h - 0,5)), Autumn' = clamp(Autumn + 0,2 (h - 0,5)).

uniform bool season_on = false;
uniform float season_leaf : hint_range(0.0, 1.0) = 1.0;
uniform float season_autumn : hint_range(0.0, 1.0) = 0.0;
uniform float season_bloom : hint_range(0.0, 1.0) = 0.0;
uniform float season_flush : hint_range(0.0, 1.0) = 0.0;
uniform vec3 season_bloom_color : source_color = vec3(1.0);
uniform bool season_palette_on = false;
uniform sampler2D season_palette : source_color, filter_linear, repeat_disable;

float rgs_hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float rgs_leaf(float h) {
	return clamp(season_leaf + 0.15 * (h - 0.5), 0.0, 1.0);
}

vec3 rgs_color(vec3 summer, float h) {
	if (!season_on) return summer;
	float autumn = clamp(season_autumn + 0.2 * (h - 0.5), 0.0, 1.0);
	vec3 c = summer;
	if (season_palette_on) {
		float lum = clamp(dot(summer, vec3(0.2126, 0.7152, 0.0722)), 0.0, 1.0);
		c = mix(summer, texture(season_palette, vec2(lum, 0.5)).rgb, autumn);
	}
	c = mix(c, vec3(0.75, 0.85, 0.45), 0.5 * season_flush);
	return mix(c, season_bloom_color, 0.6 * season_bloom);
}
