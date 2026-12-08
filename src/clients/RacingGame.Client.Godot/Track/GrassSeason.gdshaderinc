// Herbe selon la saison (plan 91, contrat-contenu-saisons.md) : couleur = mix(teinte jaunie, teinte actuelle, GrassGreen01).
// rg_grass_green vaut 1 en mode 0 ou F+22 coupé (rendu d'origine) ; posé par SeasonLook.
global uniform float rg_grass_green;

// Terrain lointain (plan 92, contrat-contenu-autres.md) : rg_season_far = (couleur cible linéaire, poids w), posé par SeasonLook ; w = 0 : rien ne change.
// Masque des pixels à dominante verte ; à n'appliquer qu'hors calque d'herbe (déjà piloté par rg_grass_green) et hors routes.
global uniform vec4 rg_season_far;

vec3 season_far(vec3 col) {
	if (rg_season_far.w <= 0.0) return col;
	float m = smoothstep(0.05, 0.15, col.g - max(col.r, col.b));
	return mix(col, rg_season_far.rgb, rg_season_far.w * m);
}

vec3 grass_season(vec3 col) {
	if (rg_grass_green >= 1.0) return col;
	return mix(vec3(0.62, 0.55, 0.36), col, clamp(rg_grass_green, 0.0, 1.0));
}
