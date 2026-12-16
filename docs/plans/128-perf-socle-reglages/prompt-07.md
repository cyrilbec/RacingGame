# Prompt 07 — Mesures après

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : mesurer le gain Godot et Unreal, mêmes conditions que les prompts 01 et 02. Aucun fichier de code.
- Condition : `qwinsta` affiche `>console`, aucune autre instance de Godot ou d'Unreal, machine au repos ; sinon `Bloqué (information manquante : session non console ou machine occupée)`. Lancer chaque commande seule, l'une après l'autre.
- Godot (une seule construction, puis `-NoBuild`) :
  1. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` (préréglage Haut décidé par l'hôte).
  2. `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild -Set "resolution_scale=100"` (équivalent de l'avant : FSR 2 sans réduction).
  Relever médiane et p99 de l'image, GPU, CPU du fil principal. Relire la ligne `INFO` après chaque mesure : limite d'images 0 et synchro coupée ; absente ou autre = `Bloqué (échec : la mesure applique un plafond)`.
- Unreal : `./tools/unreal/prepare.ps1`, `./tools/unreal/build.ps1`, puis
  1. `./tools/unreal/perf-unreal.ps1 -Tag 128-apres-haut -Set "unreal_dynamic_resolution=0"` ;
  2. `./tools/unreal/perf-unreal.ps1 -Tag 128-equiv-avant -Set "unreal_dynamic_resolution=0|resolution_scale=100|frame_rate_limit=0"`.
- Comparer aux sections « 128 — … avant » de `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md` (mêmes colonnes) et ajouter par `Add-Content` une section « 128 — après » : les quatre jeux de chiffres, les rapports après sur équivalent-avant, et, en une ligne, la part du plan 128 dans l'écart restant à 8,3 ms.
- Critères (contrat, preuves 10 et 11) : GPU Godot et `gpu_ms` Unreal au plus 0,90 fois l'équivalent de l'avant ; `ecran_pct` Unreal voisin de 67 ; `image_ms` Unreal au plus le plus grand de l'avant fois 1,02 et 8,4. Un critère manqué = `Bloqué (échec : …)` avec les chiffres ; ne rien corriger.
- Compte rendu : les chiffres clés seulement, jamais le journal.
