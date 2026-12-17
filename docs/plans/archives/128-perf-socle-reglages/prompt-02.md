# Prompt 02 — Référence Godot avant

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : relever la référence Godot sur le code encore inchangé. Aucun fichier de code.
- Condition : `qwinsta` doit afficher `>console` et aucune autre instance de Godot ou d'Unreal ne tourne ; sinon `Bloqué (information manquante : session non console ou machine occupée)`.
- Commandes, une à la fois, dans le worktree (Sebring, cockpit, Haut sont les défauts) :
  1. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` (GPU plein).
  2. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild -Set "resolution_scale=50|shadow_quality=0"` (GPU délesté).
- Relever sur les lignes `FIL` et `PERF` imprimées : médiane et p99 de l'image, GPU, CPU du fil principal. Vérifier que la ligne `INFO` annonce une limite d'images nulle et la synchro coupée ; sinon `Bloqué (échec : la mesure applique un plafond)`.
- Ajouter par `Add-Content` à `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` une section « 128 — Godot avant (Haut) » : les deux jeux de chiffres.
- Critère de sortie : deux jeux de chiffres, code de retour 0, `PASS` présents. Ne pas coller le journal dans le compte rendu.
