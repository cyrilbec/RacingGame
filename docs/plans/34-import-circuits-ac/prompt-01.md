# Prompt 01 — Mesure de l'outil actuel sur Sebring

Modèle : Haiku, thinking medium

- Objectif : mesurer, sans rien modifier, ce que donne `tools/assetto_corsa/import_ac_track.py` sur Sebring, et fixer la taille de texture retenue pour Sebring. Aucun code, aucun commit.
- Mod : `C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring`, layout `raceday`, id `sebring`. Sortie hors dépôt : `$out = "$env:TEMP\rg-ac\stages\sebring"` (supprimer avant de commencer).
- Étapes :
  1. `python -I tools/assetto_corsa/import_ac_track.py <mod> --list-layouts`.
  2. Import : `python -I tools/assetto_corsa/import_ac_track.py <mod> --layout raceday --id sebring --output $out --max-texture 0`, lancé par `Start-Process -PassThru` avec sortie redirigée vers `$env:TEMP\rg-ac\import.log` ; relever durée et pic de mémoire (`PeakWorkingSet64` lu en boucle toutes les 2 s tant que le processus tourne). Afficher seulement les lignes `AVERTISSEMENT` et `Faces de contact`.
  3. Tailles en Mio : `sebring.glb`, `terrain.bin`, `obstacles.json`, `route.json`, total de `materials/` et nombre d'images.
  4. Headless : `dotnet build src/RacingGame.Physics.Headless -c Release -v q -nologo`, puis avec `dotnet src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll --vehicles src/RacingGame.Client/vehicles --stages $env:TEMP\rg-ac\stages` : `--stage sebring` (code de retour, première ligne d'échec), `--build-drainage-map --stage sebring`, `--build-rubber-map --stage sebring` (durée, résultat, dernière ligne).
  5. Godot : copier `$out` dans `src/RacingGame.Client/stages/sebring`, lancer `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path src/RacingGame.Client --import` ; durée, 10 premières lignes `ERROR`. Puis supprimer `src/RacingGame.Client/stages/sebring` ; `git status --short` doit être vide.
- Textures : toujours en taille d'origine (`--max-texture 0`), décision de l'utilisateur. Aucune réduction, même pour contourner un échec : mémoire insuffisante, GLB refusé ou import Godot en erreur = `Bloqué (échec : <étape>, <mesure>)`.
- Validation : aucune (rien n'est modifié).
- Critère de sortie : compte rendu avec trois lignes « Acquis » exactement de cette forme :
  - `Prompt 01 : import raceday <t> s, RAM <x> Gio, GLB <y> Mio, terrain.bin <z> Mio, materials <w> Mio, <n> images.`
  - `Prompt 01 : headless --stage <ok|échec : …> ; drainage <ok|échec : …> <t> s ; gomme <ok|échec : …> <t> s ; Godot import <t> s, <ok|erreurs : …>.`
  - `Prompt 01 : défauts pour le prompt 04 : <avertissements et échecs dus à l'import, ou « aucun »>.`
