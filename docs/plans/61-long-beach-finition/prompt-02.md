# Prompt 02 — Vues et mesure de référence

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : préparer le worktree, ajouter les vues du contrat à `tools/godot/capture_track_views.json` (long_beach), cadrées en regardant les images, puis capturer `lb-avant` (sec) et `lb-avant-mouille`.
- Fichiers de départ : `tools/godot/capture_track_views.json` (~231), `capture_track_render.gd` (~40, ~120-145).
- Critère de sortie : vues commitées ; `gpu_ms` de chaque vue (seconde mesure) et vues au-dessus de 16,7 ms dans « Acquis ».
