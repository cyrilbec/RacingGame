// Herbe selon la saison (plan 91, contrat-contenu-saisons.md) : couleur = mix(teinte jaunie, teinte actuelle, GrassGreen01).
// rg_grass_green vaut 1 en mode 0 ou F+22 coupé (rendu d'origine) ; posé par SeasonLook.
global uniform float rg_grass_green;

vec3 grass_season(vec3 col) {
	if (rg_grass_green >= 1.0) return col;
	return mix(vec3(0.62, 0.55, 0.36), col, clamp(rg_grass_green, 0.0, 1.0));
}
