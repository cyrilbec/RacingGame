# Prompt 01 — Base, surfaces et listes de circuits

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-import.md](contrat-import.md).

- Préalable : le plan 47 (Daytona) doit être terminé (archivé dans `docs/plans/archives/47-daytona/` sur `feature/daytona` ou sur `main`). Sinon : `Bloqué (plan 47 non terminé)`, aucun changement. S'il l'est : `git merge --no-ff main` si Daytona y est fusionné, sinon `git merge --no-ff feature/daytona` ; conflit : `Bloqué` avec la liste des fichiers.
- Objectif : créer `surface-maps/long_beach.json`, ajouter la ligne d'information « absent du mod » de l'importeur, faire accepter `long_beach` aux outils qui listent les circuits. Aucun import réel.
- Fichiers de départ : `tools/content/assetto_corsa/import_ac_track.py` (`model_files` ~112) ; `test_import_ac_track.py`, `ac_track_fixture.py` (mini-mod).
- Listes : ajouter `long_beach` (nom affiché « Long Beach ») partout où `daytona` figure dans `tools/godot/` (`bake-far-height.ps1`, `bake_far_height.gd`, `capture-track-render.ps1` y compris la liste « tous », `capture_track_render.gd`) : `grep -rn daytona tools/godot` donne les lignes. Les vues de capture viennent au prompt 05.
- Documentation : `tools/README.md` et `docs/import-circuit-assetto-corsa.md`, mêmes lignes que celles qui citent `daytona` dans les listes de circuits.
- Scénarios d'itération : aucun headless ; `python -I -m unittest discover -s tools/content/assetto_corsa -p test_import_ac_track.py`.
- Critère de sortie : tests Python verts, `grep -rn long_beach tools/godot` couvre chaque fichier qui cite `daytona`.
