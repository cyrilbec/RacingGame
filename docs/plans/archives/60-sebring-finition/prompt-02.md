# Prompt 02 — Vues et mesure de référence

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : préparer le worktree, ajouter les vues du contrat à `tools/godot/capture_track_views.json` (sebring), cadrées en regardant les images, puis capturer `-Tag sf-avant` (sec) et `-Tag sf-avant-mouille` (`-State mouille`, `-Compare` absent).
- Fichiers de départ : `tools/godot/capture_track_views.json` (clés `name`, `station`, `offset`, `height`, `lookAhead`, `pitchDeg`, `gpu`), `capture_track_render.gd` (~40, ~120-145).
- `captures/rendu-piste/sf-avant` ne sera plus jamais effacé.
- Critère de sortie : vues commitées ; dans « Acquis » le `gpu_ms` de chaque vue (seconde mesure) et la liste des vues au-dessus de 16,7 ms.
