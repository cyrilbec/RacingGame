# Chantier « gouttes-carrosserie » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-12-03)

- Gouttes actuelles : `drop_offset()` dans `src/RacingGame.Client/Vehicle/CarSurfaceCommon.gdshaderinc` (l.67-73). Un dôme aléatoire par cellule de la carrosserie, sans mémoire. Présence = `wet * 0.6 * (1 - smoothstep(5, 15, speed_mps))` : elles disparaissent au-delà de 15 m/s.
- Appelée depuis `CarSurface.gdshaderinc` (l.112) et `CarGlass.gdshader` (l.39, pare-brise, hors périmètre).
- Uniforms envoyés par `VehicleSurfaceMaterials.ApplySurfaceState` (`VehicleSurfaceMaterials.cs` l.267-276) : `wet`, `speed_mps`, etc.
- Vitesse disponible côté client : `view.Dynamics.SpeedMps` (`VehicleSurfaceState.cs` l.51). L'accélération se dérive de la variation de cette vitesse d'une image à l'autre : pas de nouveau champ dans `FrameView`, donc pas de contrat hôte modifié.
- Physique, solveur, empreintes headless : aucun changement. Le chantier est purement client.

## Décisions

- 2026-12-03 : option B retenue (simulation de film d'eau sur GPU, `SubViewport` en ping-pong, voiture du joueur seule). Option A (shader + flux piloté) écartée pour le joueur ; réservée aux adversaires si besoin plus tard, hors périmètre.
- Priorité : ressenti visuel (cohérence avec le freinage et les virages).
- Critère « réussi si » : au freinage les gouttes coulent vers l'avant, en virage vers l'extérieur, elles restent visibles à haute vitesse, et les gouttes voisines se rejoignent en flaques avant de couler.
- Hors périmètre : adversaires, pare-brise (`CarGlass.gdshader`, plan 40), frontière hôte.
- Pas de scénario headless (rendu) : la validation est un script Godot (`tools/verify_water_film.gd`), lancé au dernier prompt, et l'essai en jeu.

## Pré-mortem

- Boucle de rétroaction de la `SubViewport` mal synchronisée (lecture de l'image courante au lieu de la précédente) : résultat qui clignote ou s'effondre. Parade : deux viewports, lecture strictement de l'autre, un pas par image, vérifié par le script.
- Coût GPU : une passe 256×256 par voiture du joueur, à mesurer dans le script (temps de rendu du viewport).
- Accélération bruitée (variation de vitesse image par image) : lissage exponentiel avant l'injection, sinon l'eau tremble.
- Gouttes qui « remontent » ou traversent les bords de la carrosserie : bords clos par masque (zone de carrosserie seulement).
