# Prompt 06 — Mesures : ombres précalculées contre temps réel

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-precalcul.md](contrat-precalcul.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : rendre les chiffres des preuves 5, 6 et 7. Aucun fichier de code.
- Condition : `qwinsta` affiche `>console` et aucune autre instance Godot ou Unreal ne tourne (une instance étrangère : ne pas la fermer, attendre en arrière-plan) ; sinon `Bloqué (information manquante : session non console ou machine occupée)`. Le cache de Sebring existe (`content/stages/sebring/cache/static-shadows/`) ; sinon le générer par `./tools/godot/bake-static-shadows.ps1 -Stage sebring` et relever la ligne `STATICSHADOWS`.
- Commandes, une à la fois, depuis le worktree :
  1. `./tools/godot/capture-track-render.ps1 -Stage sebring -State sec -Tag static-0 -Set "static_shadows=0"`, puis `-Tag static-1 -Set "static_shadows=1"`.
  2. `python -I tools/godot/compare_static_shadows.py <captures static-0> <captures static-1>` (dossiers `captures/rendu-piste/<tag>/`) : relever chaque ligne `COMPARE`, code de retour.
  3. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -Set "static_shadows=0"`, puis `-NoBuild -Set "static_shadows=1"`. Relever médiane et p99 de l'image, GPU, CPU du fil principal.
- Écarts : borne de `compare_static_shadows.py` franchie ou gain inférieur à 0,5 ms = `Bloqué (échec : <métrique et valeur>)`, jamais un seuil élargi. Code de retour 1 de Godot dû aux erreurs connues `res://res:` en fermeture : ne fait pas échouer une mesure dont les lignes `PASS`, `FIL` et `PERF` sont présentes.
- Ajouter par `Add-Content` à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` une section « 131 — ombres précalculées, Sebring Haut » : lignes `COMPARE`, deux jeux de chiffres de perf, durée et octets du cuit. Compte rendu : chiffres clés, pas de journal.
