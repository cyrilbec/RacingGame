# Règles de l'import

- Lire avant d'agir : `.claude/skills/import-circuit/portes.md` (commandes, portes, machine) et, dans `tools/content/assetto_corsa/retours.md`, les sections utiles au prompt.
- La recette `tools/content/assetto_corsa/recipes/road_atlanta.json` est la seule source des options d'import. Aucun fichier généré retouché à la main ; seuls `materials_look.json` et les configurations s'écrivent.
- Mod en lecture seule. Magasin de ressources : jamais écrit (`-NoStore`).
- Interdits : élargir un seuil, retirer une assertion, modifier les données d'un circuit livré, écrire dans l'index, push, `main`.
- Importeur ou outil modifié : test sur le mini-mod et `python -I tools/content/assetto_corsa/check_recipes.py` identique.
- Sorties dans `artifacts/ac-import/road_atlanta/`, `artifacts/ac-essai/road_atlanta/`, `artifacts/ac-validation/road_atlanta/`.
- Compte rendu : 5 lignes au plus, avec `Statut : …`, les chiffres des portes, les décisions prises et les lignes « Acquis ». Défaut nouveau pour `retours.md` : le nommer dans « Acquis ».
- Commit avec chemins explicites, après `python -I tools/check_plans.py`.
