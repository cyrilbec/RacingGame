# Prompt 09 — Attributs de vent dans les modèles d'arbres

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- Objectif : écrire la couche `wind` dans `hd_tree` et `hd_palm`, régénérer leurs essences.
- Avant tout : si le plan 61 est déjà dans `main`, fusionner `main` dans la branche.
- Fichiers de départ : `tools/content/blender/vegetation/hd_tree.py` (`branch_radii` ~l.279, géométrie des cartes ~l.600, `make_mesh` ~l.851), `hd_palm.py`, `common.py` (`export_variant` ~l.792), `build-vegetation.ps1`, `tools/content/sync-assets.ps1`.
- Régénérer par `build-vegetation.ps1 -Species <id> -NoPreview`, une essence à la fois. Les GLB restent dans le worktree : aucune copie vers le dossier des ressources partagé (finalisation).
- Contrôle à écrire : script Python qui lit les GLB et vérifie par essence et LOD : `TEXCOORD_1` présent, `u` et `v` dans [0 ; 1], maximum de `u` > 0,9, `u` = 0 au pied ; triangles et boîtes englobantes inchangés par rapport aux modèles d'avant.
- Critère de sortie : contrôle vert sur toutes les essences HD.
