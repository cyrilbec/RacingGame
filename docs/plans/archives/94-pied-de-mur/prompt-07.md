# Prompt 07 — Modèles des petits objets

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-objets.md](contrat-objets.md).

- Objectif et périmètre : les quatre modèles `wf_*`, leurs entrées dans `assets.json` et leur source dans `content/trackside/SOURCES.md`.
- Fichiers de départ : `tools/content/blender/trackside/build-trackside-library.ps1`, `build.py` (`Geo`, `to_blender`), `ambiance.py` (exemple à niveaux) ; nouveau script `wallfoot.py` à côté.
- Géométrie générée par script (aucune ressource externe), couleurs unies par matériau, tirages à graine fixe.
- Scénarios d'itération : aucun.
- Critère de sortie : quatre GLB dans les budgets de triangles (les afficher). Aucune prise de vue.
