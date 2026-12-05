# Contrat — budget GPU, captures et worktree

Lu par tous les prompts visuels.

## Worktree neuf (une fois)

`./tools/content/sync-assets.ps1` ; `$env:RACINGGAME_GODOT="C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe"` ; `./tools/content/build-trackside.ps1 -Stage sebring` ; import `& $env:RACINGGAME_GODOT --headless --path src/clients/RacingGame.Client.Godot --import` (à relancer s'il plante).

## Capture

`./tools/godot/capture-track-render.ps1 -Tag <tag> -Stage sebring -State sec -Compare sf-avant`. Ne pas rediriger sa sortie (échec sous PS 5.1). Le dossier `captures/rendu-piste/<tag>` est effacé avant capture : ne jamais réutiliser `sf-avant`. Tag : `sf-pNN`. `gpu.txt` : une ligne par vue `gpu: true`. Mesurer deux fois, garder la seconde. Avant une mesure : aucune autre instance du jeu ouverte, et annoncer la résolution (3440×1440) dans le compte rendu.

## Budget

- Haut : chaque vue `gpu: true` ≤ 16,7 ms. Une vue déjà au-dessus ne prend pas plus de +0,5 ms.
- Dépassement : réduire dans l'ordre distances de niveaux, ombres, densité, triangles LOD0. Toujours au-dessus : le noter dans « Acquis » avec le coût mesuré.
- Ultra : pas de limite ; distances et densités les plus généreuses.

## Jugement

Regarder les images, les décrire en une phrase par défaut restant ; trois itérations au plus. Un résultat moins bon que l'original du mod ne se garde pas : revenir à l'original et le dire.

## Vues (créées au prompt 02)

`tour01` à `tour12` (stations 250 puis tous les 487 m, `gpu: true`), `beton-ligne`, `beton-virage` (dernier virage), `paddock`, `public`, `horizon` ; vues existantes gardées. `public`, `paddock` aussi `gpu: true`. `hotel` (`gpu: true`) : hôtel vu depuis l'approche de l'épingle (station environ 1960).
