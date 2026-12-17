# Prompt 02 — Sondes Godot et mesure de base

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections F et G), [contrat-preuves.md](contrat-preuves.md).

- Objectif : ajouter les deux sondes Godot (images lentes, saut d'herbe) sans changer le comportement du jeu, puis relever la base.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/GrassBlades.cs` (`GrassBlades._Process`, `Build`, `Release`, champ `_lastAt`), `tools/godot/perf_ablation.gd` (`run`, `measure_main_thread`, `log_line`), `tools/godot/perf-ablation.ps1` (paramètres, `$extra`, filtre de lignes `Select-String`), `tools/godot/nettrace_spikes.cs`.
- Étapes :
  1. `GrassBlades` : ajouter `ForgetCells`, `PendingCells`, `TakeWorstProcessMs` (section F), un `Stopwatch` autour du corps de `_Process`. Aucun autre changement.
  2. `perf_ablation.gd` : option `--grass-jump` et ligne `HERBE saut …` ; dans `measure_main_thread`, la ligne `FIL   images > 16,7 ms : N sur M` (colonne « image » de `_mt_rows`, en µs). `perf-ablation.ps1` : drapeau `-GrassJump` (passe `--grass-jump`), et `HERBE` ajouté au motif des lignes affichées.
  3. `dotnet build RacingGame.sln -c Debug` puis `./tools/test.ps1 -Palier unit,architecture`.
  4. Mesure (exclusif machine) : `qwinsta` doit montrer `>console` et aucun autre Godot ne doit tourner (sinon attendre au plus 10 min en arrière-plan, puis `Bloqué (échec : machine occupée)` ; ne jamais fermer un processus étranger). Lancer `./tools/godot/perf-ablation.ps1 -MainThread -Trace -Seconds 62` puis `dotnet run tools/godot/nettrace_spikes.cs -- artifacts/perf-ablation/sebring-sec-Haut-fil.nettrace`, puis `./tools/godot/perf-ablation.ps1 -GrassJump`. Attente bornée sur chaque lancement.
  5. Écrire `artifacts/perf-allocations/base.md` (section G du contrat : collectes par génération, pauses GC, `ALLOC` par site du jeu à 1 Ko/s ou plus avec fil, `RAFALE pics` et pics avec pause GC, `FIL images > 16,7 ms`, `HERBE saut`). Ne jamais recopier la trace.
- Critère de sortie : build et palier unitaire et architecture verts ; `base.md` existe et chaque ligne de la section G y figure ; le compte rendu cite les 5 sites `ALLOC` les plus gros et dit si `VehicleSurfaceState`/`WaterFilm` en fait partie. Commit des fichiers de code et de `tools/` seulement.
