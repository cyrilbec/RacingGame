# Prompt 01 — Mesure de l'outil actuel sur Sebring

Modèle : Haiku, thinking medium

- Objectif : mesurer, sans rien modifier, ce que donne `tools/assetto_corsa/import_ac_track.py` sur Sebring, et fixer la taille de texture retenue pour Sebring. Aucun code, aucun commit.
- Mod : `C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring`, layout `trackday`, id `sebring`. Sortie hors dépôt : `$out = "$env:TEMP\rg-ac\stages\sebring"` (supprimer avant de commencer).
- Étapes :
  1. `python -I tools/assetto_corsa/import_ac_track.py <mod> --list-layouts`.
  2. Import : `python -I tools/assetto_corsa/import_ac_track.py <mod> --layout trackday --id sebring --output $out --max-texture 0`, lancé par `Start-Process -PassThru` avec sortie redirigée vers `$env:TEMP\rg-ac\import.log` ; relever durée et pic de mémoire (`PeakWorkingSet64` lu en boucle toutes les 2 s tant que le processus tourne). Afficher seulement les lignes `AVERTISSEMENT` et `Faces de contact`.
  3. Tailles en Mio : `sebring.glb`, `terrain.bin`, `obstacles.json`, `route.json`, total de `materials/` et nombre d'images.
  4. Headless : `dotnet build src/RacingGame.Physics.Headless -c Release -v q -nologo`, puis avec `dotnet src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll --vehicles src/RacingGame.Client/vehicles --stages $env:TEMP\rg-ac\stages` : `--stage sebring` (code de retour, première ligne d'échec), `--build-drainage-map --stage sebring`, `--build-rubber-map --stage sebring` (durée, résultat, dernière ligne).
  5. Godot : copier `$out` dans `src/RacingGame.Client/stages/sebring`, lancer `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path src/RacingGame.Client --import` ; durée, 10 premières lignes `ERROR`. Puis supprimer `src/RacingGame.Client/stages/sebring` ; `git status --short` doit être vide.
- Règle des textures : on garde 0 (taille d'origine) sauf si GLB > 2 Gio, pic de mémoire Python > 75 % de la RAM physique, erreur Godot sur `sebring.glb` ou import Godot > 20 min. Dans ce cas, refaire les étapes 2, 3 et 5 avec `--max-texture 2048` et retenir 2048 s'il passe ; sinon `Bloqué (échec : …)`.
- Validation : aucune (rien n'est modifié).
- Critère de sortie : compte rendu avec trois lignes « Acquis » exactement de cette forme :
  - `Prompt 01 : import trackday <t> s, RAM <x> Gio, GLB <y> Mio, terrain.bin <z> Mio, materials <w> Mio ; textures Sebring = <0|2048>.`
  - `Prompt 01 : headless --stage <ok|échec : …> ; drainage <ok|échec : …> <t> s ; gomme <ok|échec : …> <t> s ; Godot import <t> s, <ok|erreurs : …>.`
  - `Prompt 01 : défauts pour le prompt 04 : <avertissements et échecs dus à l'import, ou « aucun »>.`
