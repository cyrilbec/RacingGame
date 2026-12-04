# Prompt 03 — Inventaire des arbres

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-arbres.md](contrat-arbres.md).

- Objectif : ajouter à `extract_card_trees.py` les options `--inventory` et `--csp-list` (lecture et appariement seulement), lancer l'inventaire sur le GLB de `long_beach`, et rendre la règle (`R1`, `R2` ou `BLOQUE`). Aucun `vegetation.json` écrit.
- Fichiers de départ : ceux du contrat ; `test_extract_card_trees.py` (repère ~139).
- Tests ajoutés : lecture d'une ligne CSP (cas numérique du contrat, ligne vide ignorée) ; appariement à 3 m sur un jeu synthétique (un apparié, un non apparié) ; choix de règle aux trois issues.
- Commande : `python -I tools/content/assetto_corsa/extract_card_trees.py --stage content/stages/long_beach --inventory --csp-list C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024\extension\csp_trees\tree_pos_3D.txt --report artifacts/vegetation/long_beach/inventory.json` (adapter aux noms d'arguments existants de `main`).
- La sortie de Sebring ne change pas : régénérer dans `artifacts/` avec sa config et comparer à `content/stages/sebring/vegetation.json`.
- Scénarios d'itération : aucun headless ; `python -I -m unittest discover -s tools/content/assetto_corsa -p test_extract_card_trees.py`.
- Critère de sortie : tests verts, inventaire produit. « Acquis » : `rule`, `kn5Groups`, `cspTrees`, `cspMatched`, `kn5Matched`, `medianTrianglesPerGroup`, liste des matériaux d'arbres.
