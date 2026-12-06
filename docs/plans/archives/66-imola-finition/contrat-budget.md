# Contrat — préparation Godot, captures et budget GPU

## Préparation (une fois, après la chaîne)

`$env:RACINGGAME_GODOT="C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe"` ; `./tools/content/blender/trackside/build-trackside-library.ps1` ; `./tools/content/build-trackside.ps1 -Stage imola_2024` ; import `& $env:RACINGGAME_GODOT --headless --path src/clients/RacingGame.Client.Godot --import` (long : en arrière-plan ; plantage connu au premier essai : relancer la bibliothèque puis l'import).

## Échecs connus (ne pas corriger)

`architecture` « taille des fichiers » sur des fichiers non touchés ; végétation d'un autre circuit dont le GLB manque au worktree. La liste à jour est dans « Acquis » (prompt 01).

## Capture

`./tools/godot/capture-track-render.ps1 -Tag im-fin -Stage imola_2024 -State sec`. Ne pas rediriger sa sortie (échec sous PS 5.1). Le dossier du tag est effacé avant capture. Mesurer deux fois, garder la seconde, aucune autre instance du jeu ouverte, annoncer 3440×1440.

## Budget

- Haut : chaque vue `gpu: true` ≤ 16,7 ms.
- Dépassement : réduire distances de niveaux, ombres, densité, triangles LOD0, dans cet ordre.
- Ultra : pas de limite.

## Vues (créées au prompt 14)

`tour01` à `tour12` (stations 150 puis tous les 400 m), `tamburello`, `tosa`, `rivazza`, `stands`, `tribunes`, `paddock` (stations relevées au prompt 01), toutes `gpu: true` ; vues existantes de `imola_2024` gardées (`tools/godot/capture_track_views.json`).
