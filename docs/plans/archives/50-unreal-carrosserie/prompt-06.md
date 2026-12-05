# Prompt 06 — Film d'eau de la carrosserie

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-carrosserie.md](contrat-carrosserie.md) (« Film d'eau »).

- Objectif et périmètre : `FRacingCarWaterFilm` (deux cibles 256² en alternance), `M_RgCarWaterFilmStep` généré, `FilmTex` branché sur les instances de la voiture. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/WaterFilm.cs` (l.12, référence), `Vehicle/WaterFilmStep.gdshader` (l.16-33, référence), `RacingCarPawn.cpp`, `tools/unreal/build_materials.py`.
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p06 -Views car -State pluie`.
- Critère de sortie : contrôle à l'œil sur `toit` et `avant34` : carrosserie mouillée, plus sombre et plus lisse qu'en `p05` sec ; aucune erreur de cible de rendu dans le journal.
