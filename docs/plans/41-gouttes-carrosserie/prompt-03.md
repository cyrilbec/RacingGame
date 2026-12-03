# Prompt 03 — Gouttes lues depuis le film sur la carrosserie

Modèle : Sonnet, thinking medium (logique de rendu existante à modifier sans régresser les adversaires).

Contrats à lire : [contrat-film.md](contrat-film.md).

- Objectif et périmètre : dans `drop_offset`, quand `water_film_active` est vrai, la normale et la présence des gouttes viennent du film (`water_film`), au lieu de la cellule aléatoire. Les adversaires gardent l'ancien comportement, identique au bit.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/CarSurfaceCommon.gdshaderinc` (`drop_offset`, l.67-73 ; présence l.73 avec `speed_mps`). Appel : `src/RacingGame.Client/Vehicle/CarSurface.gdshaderinc` (l.112). Ne pas toucher à `CarGlass.gdshader`.
- Scénarios d'itération : aucun `RG_ONLY`. Contrôle : `dotnet build src/RacingGame.Client -c Debug`.
- Critère de sortie : quand `water_film_active` est faux, le code produit le même résultat qu'avant (comparaison de la branche non modifiée). Quand il est vrai, la présence ne s'éteint plus à haute vitesse. Build vert.
- Essai en jeu (`— essai en jeu`) : Porsche 992 sous la pluie, freinage et virage ; à haute vitesse les gouttes restent ; pas de clignotement. Lister les essais dans le compte rendu.
