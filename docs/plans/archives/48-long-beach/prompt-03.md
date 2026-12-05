# Prompt 03 — Inventaire des arbres

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-arbres.md](contrat-arbres.md).

Amendé après un premier `BLOQUE` (repris par escalade) : la règle R1/R2/BLOQUE sur la liste CSP est remplacée par le classement par matériau du contrat (section « Décision »).

- Objectif : ajouter à `extract_card_trees.py` l'option `--inventory` (et `--csp-list`, information seulement), lancer l'inventaire sur le GLB de `long_beach`, et rendre la règle (`R2` ou `AUCUN`). Aucun `vegetation.json` écrit.
- Fichiers de départ : ceux du contrat ; `test_extract_card_trees.py` (repère ~139).
- Tests ajoutés : lecture d'une ligne CSP (cas numérique du contrat, ligne vide ignorée) ; inventaire synthétique (cartes croisées `carte`, étoile soudée en un arbre, tronc `3D`, buisson `petit`, `streetsigns` exclu, appariement CSP à 3 m) ; soudure des composantes ; choix de règle et `material_kind`.
- Commande : `python -I tools/content/assetto_corsa/extract_card_trees.py --stage content/stages/long_beach --inventory --csp-list C:\Projets\RacingGame-ressources\ac_tracks\long_beach_2024\extension\csp_trees\tree_pos_3D.txt --report artifacts/vegetation/long_beach/inventory.json`.
- La sortie de Sebring ne change pas : régénérer dans `artifacts/` avec sa config et comparer à `content/stages/sebring/vegetation.json`.
- Scénarios d'itération : aucun headless ; `python -I -m unittest discover -s tools/content/assetto_corsa -p test_extract_card_trees.py`.
- Critère de sortie : tests verts, inventaire produit. « Acquis » : `rule`, `kn5Groups`, `cardGroups`, `groups3D`, `cardMaterials`, `cspMatched`/`cspTrees`.
