# Contrat — budget GPU, captures et worktree

Lu par tous les prompts visuels.

## Worktree neuf (une fois)

`./tools/content/sync-assets.ps1` ; `$env:RACINGGAME_GODOT="C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe"` ; `./tools/content/build-trackside.ps1 -Stage long_beach` (sans lot : rien) ; import `& $env:RACINGGAME_GODOT --headless --path src/clients/RacingGame.Client.Godot --import` (à relancer s'il plante ; GLB d'environ 950 Mio, long).

## Capture

`./tools/godot/capture-track-render.ps1 -Tag <tag> -Stage long_beach -State sec -Compare lb-avant`. Ne pas rediriger sa sortie (échec sous PS 5.1). Le dossier du tag est effacé avant capture : ne jamais réutiliser `lb-avant`. Tag : `lb-pNN`. Mesurer deux fois, garder la seconde, aucune autre instance du jeu ouverte, annoncer 3440×1440 dans le compte rendu.

## Budget

- Haut : chaque vue `gpu: true` ≤ 16,7 ms. Une vue déjà au-dessus ne prend pas plus de +0,5 ms.
- Dépassement : réduire distances de niveaux, ombres, densité, triangles LOD0, dans cet ordre ; sinon le noter dans « Acquis » avec le coût.
- Ultra : pas de limite.

## Jugement

Regarder les images, une phrase par défaut restant, trois itérations au plus. Moins bon que le mod : revenir à l'original et le dire.

## Vues (créées au prompt 02)

`tour01` à `tour10` (stations 150 puis tous les 310 m, `gpu: true`), `murs`, `grillage`, `facades`, `marina`, `parc`, `tribunes`, `tunnel`, `aerien`, `horizon` ; vues existantes gardées. `tribunes`, `marina`, `facades` aussi `gpu: true`.
