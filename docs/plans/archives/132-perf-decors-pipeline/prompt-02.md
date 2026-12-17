# Prompt 02 — Référence avant (appels de dessin, objets, occultation)

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : ajouter à la mesure Godot le compte d'objets et de nœuds de décor, puis relever la référence sur le code encore sans regroupement, occultation active (correctif intégré) et coupée.
- Fichier : `tools/godot/perf_ablation.gd` (fonction `measure` qui calcule `draws`, ligne `PERF`). Ajouter `objets` : moyenne de `Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME)` sur les images, imprimée à la suite de `dessins` dans la ligne `PERF` (même format que `dessins`). Ajouter, une fois la scène chargée, une ligne `INFO  decor : N MeshInstance3D, M MultiMeshInstance3D, S surfaces` (parcours de l'arbre du jeu, `get_surface_count()` du maillage de chaque `MeshInstance3D`).
- Condition : `qwinsta` affiche `>console` et aucune autre instance de Godot ou d'Unreal ne tourne ; sinon `Bloqué (information manquante : session non console ou machine occupée)`.
- Commandes, une à la fois, depuis le worktree : `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30` puis `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 30 -NoBuild -Set "godot_occlusion_culling=0"`. Le code de retour 1 dû aux erreurs de fermeture déjà connues ne fait pas échouer la mesure si les lignes `FIL`, `PERF` et `PASS` sont présentes.
- Relever : médiane et p99 de l'image, `dessins`, `objets`, ligne `INFO decor`, ligne `OCCULTEURS nombre=… triangles=…` (doit être > 0 en occultation active, sinon `Bloqué (échec : occulteurs inactifs)`), absence d'erreur `res://` au chargement.
- Ajouter à `mesures.md` (chemin du contrat) une section « 132 — Référence avant » avec les deux jeux de chiffres. Ne pas coller le journal.
- Critère de sortie : deux jeux de chiffres, `PASS` présents, `OCCULTEURS` > 0. Compte rendu : « Acquis » avec les chiffres de référence.
