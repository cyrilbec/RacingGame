# Prompt 02 — Imola : arbres nus et palettes d'automne

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-contenu-autres.md](contrat-contenu-autres.md).

- Objectif : 10 variantes nues (`plane_tree`, `lombardy_poplar`, v0 à v4), avec LOD et imposteurs, et les palettes `plane_tree` et `lombardy_poplar`, avec les outils du plan 91 (`build-vegetation.ps1 -State bare`, `make_palettes.py`).
- Références : `RacingGame-ressources\references\arbres\<essence>\` si présentes ; photos d'automne citées dans `content/vegetation/README.md`.
- Scénarios : `python -I tools/content/check_phenology.py` et les contrôles de végétation existants.
- Critère de sortie : fichiers produits, budgets de triangles à ±20 % des variantes feuillues.
