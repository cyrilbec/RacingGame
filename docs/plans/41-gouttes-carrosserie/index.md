# Chantier « gouttes-carrosserie » — index

Orchestrateur : Haiku, thinking low

Objectif : sur la voiture du joueur sous la pluie, les gouttes de la carrosserie coulent selon le freinage et les virages, fusionnent en flaques et restent visibles à haute vitesse. Simulation d'un film d'eau sur GPU (`SubViewport` en ping-pong). Détail dans `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 41-gouttes-carrosserie

## Règles communes

- Client uniquement : aucune lecture hors de `RacingGame.Host` (`FrameView`, `SessionInfo`, commandes) ; l'accélération se dérive de `view.Dynamics.SpeedMps`.
- Physique, solveur et empreintes headless intouchés : pas de `--update-fingerprints`.
- Pas de scénario headless (rendu). Validation des prompts : `dotnet build src/RacingGame.Client -c Debug` ; validation GPU par `tools/verify_water_film.gd` au prompt 04.
- Essai en jeu obligatoire au prompt 04.

## Contrats figés

- [contrat-film.md](contrat-film.md) : classe `WaterFilm`, shader de pas, uniforms de carrosserie, accélération dérivée. Lu par les prompts 01, 02, 03.

## Acquis

- Prompt 01 : `WaterFilm` (Create/Step/Texture/Reset, ping-pong de 2 SubViewport) et `WaterFilmStep.gdshader` créés dans `Vehicle/` ; build Debug sans erreur, compilation GPU à vérifier au prompt 04.
- Prompt 02 : accélération lissée `AccelFromSpeed`, `WaterFilm` stepé chaque image sur `VehicleView` du joueur, uniforms `water_film` / `water_film_active` envoyés via `ApplySurfaceState` ; build Debug vert, GPU et essai en jeu au prompt 04.
- Prompt 03 : `drop_offset` lit présence et normale du film pour le joueur (`water_film_active`), adversaires inchangés ; mapping UV carrosserie estimé (2,1 m × 4,8 m), à calibrer en jeu.
- Prompt 04 : `tools/verify_water_film.gd` ajouté, 5 PASS en console Godot (shader compilé, capture `artifacts/gouttes-carrosserie/film.png` non commitée) ; `WaterFilm` C# testé seulement par le build ; essai en jeu restant.

## Prompts

- [Prompt 01 — Simulation du film d'eau (classe et shader de pas)](prompt-01.md) — Fait
- [Prompt 02 — Injection : accélération dérivée et uniforms du joueur](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Gouttes lues depuis le film sur la carrosserie](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Script Godot de contrôle du film](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 04
