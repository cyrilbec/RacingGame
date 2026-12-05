# Contrat — budget GPU, captures et préparation Godot

Lu par les prompts 18 et 21.

## Préparation (une fois, après la chaîne)

`$env:RACINGGAME_GODOT="C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe"` ; `./tools/content/build-trackside.ps1 -Stage long_beach` ; import `& $env:RACINGGAME_GODOT --headless --path src/clients/RacingGame.Client.Godot --import` (à relancer s'il plante ; GLB d'environ 950 Mio, long : en arrière-plan).

## Capture

`./tools/godot/capture-track-render.ps1 -Tag lb-fin -Stage long_beach -State sec`. Ne pas rediriger sa sortie (échec sous PS 5.1). Le dossier du tag est effacé avant capture. Mesurer deux fois, garder la seconde, aucune autre instance du jeu ouverte, annoncer 3440×1440 dans le compte rendu.

## Budget

- Haut : chaque vue `gpu: true` ≤ 16,7 ms.
- Dépassement : réduire distances de niveaux, ombres, densité, triangles LOD0, dans cet ordre.
- Ultra : pas de limite.

## Vues (créées au prompt 18)

`tour01` à `tour10` (stations 150 puis tous les 310 m), `tribunes`, `marina`, `facades`, toutes `gpu: true` ; vues existantes gardées. Fichiers de départ : `tools/godot/capture_track_views.json` (~231), `capture_track_render.gd` (~40, ~120-145).
