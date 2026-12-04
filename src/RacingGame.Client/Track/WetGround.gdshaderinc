// Sol détrempé (herbe, terre, terrain) : l'eau remplit les pores, la teinte est divisée par deux à saturation et ravivée.
// wet : rg_offroad_wetness (0 sec, 1 détrempé), déclaré par le shader qui inclut ce fichier.
vec3 wet_ground(vec3 col, float wet) {
	float luma = dot(col, vec3(0.299, 0.587, 0.114));
	return max(mix(vec3(luma), col, 1.0 + 0.25 * wet), vec3(0.0)) * (1.0 - 0.5 * wet);
}
