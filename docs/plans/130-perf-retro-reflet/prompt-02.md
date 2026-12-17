# Prompt 02 — Outil de mesure et référence avant

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : rendre mesurables le coût des rétroviseurs et de la sonde avec le planning du 128, relever la référence « avant » et choisir la technique de relance de la sonde par la règle écrite d'avance. Aucun code du jeu.
- Fichiers de départ : `tools/godot/perf_ablation.gd` (fonctions build_tests, measure_main_thread, measure, toggle, run), `tools/godot/perf-ablation.ps1` (paramètres, variable $extra, motif des lignes affichées), `tools/README.md` (entrée perf-ablation).
- Étapes :
  1. `build_tests` : les essais « rétroviseurs coupés » et « sonde masquée » de `contrat-mesures.md` (les `SubViewport` du nœud `Mirrors` sont collectés quel que soit leur mode ; remplacer l'essai « sonde de carrosserie figée » par « sonde masquée »). Les autres essais ne changent pas.
  2. Option `--probe-modes` et ligne `SONDE`, drapeau `-Probe` de `perf-ablation.ps1` (passe `--probe-modes`, ajoute `SONDE|VERDICT` au motif affiché), entrée dans `tools/README.md`.
  3. Mesures (`qwinsta` `>console`, une instance à la fois, attente bornée) : `./tools/godot/perf-ablation.ps1 -Probe`, puis `./tools/godot/perf-ablation.ps1 -NoBuild -Only "rétroviseurs coupés|sonde masquée"`, puis `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild`.
  4. Écrire `artifacts/perf-retro-reflet/avant.md` : charge machine, lignes `SONDE`, `VERDICT sonde`, gains des deux ablations, `FIL` image moyenne, médiane, p99, rendu, `FIL images > 16,7 ms`. Ajouter une section « 130 — avant » à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (`Add-Content`).
- Un code de retour 1 de Godot dû aux erreurs « Resource file not found: res://res: » à la fermeture est préexistant : ne pas échouer si les lignes PASS, PERF et FIL sont présentes.
- Contrôle : aucun C# touché, pas de palier. Preuve 2. Commit : `tools/godot/perf_ablation.gd`, `tools/godot/perf-ablation.ps1`, `tools/README.md`.
- Compte rendu : verdict (`T0` ou `T1`), les deux coûts « avant » (rétroviseurs coupés, sonde masquée) et l'image moyenne ; ces lignes vont dans l'Acquis.
