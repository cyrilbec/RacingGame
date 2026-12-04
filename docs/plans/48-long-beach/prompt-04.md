# Prompt 04 — Arbres 3D

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-arbres.md](contrat-arbres.md).

- Objectif : produire `content/stages/long_beach/vegetation.json` selon la règle rendue par le prompt 03 (« Acquis »), avec les essences existantes. Aucune essence nouvelle, aucun travail Blender.
- Règle `BLOQUE` : `Bloqué (règle BLOQUE)` avec l'inventaire, sans changement.
- `R1` : mode production de `--csp-list` (section « Production » du contrat). `R2` : config `vegetation/long_beach.json`. Lancer avec `--report` et `--sheet`, regarder la planche une fois.
- Fichiers de départ : `extract_card_trees.py` (`extract` ~194), `vegetation/sebring.json`, `test_extract_card_trees.py`, `content/stages/README.md` « Arbres 3D » (~32-41), `tools/godot/verify_vegetation.gd` (circuit en argument depuis le plan 47), `tools/verify.ps1` (jobs de végétation Sebring et Daytona).
- Ajouter le job `verify_vegetation.gd` de `long_beach` dans `verify.ps1`, sur le modèle de celui de Daytona.
- Test ajouté (R1) : production sur un jeu synthétique (un arbre apparié prend la hauteur du groupe, un non apparié H × size).
- Sortie de Sebring identique (régénérer, comparer).
- Documentation : `content/stages/README.md` « Arbres 3D » : une phrase sur `--csp-list` si R1.
- Scénarios d'itération : tests Python `test_extract_card_trees.py` ; `verify_vegetation.gd` pour `sebring` et `long_beach`.
- Critère de sortie : contrôles verts, aucun arbre à moins de 1 m du bord de route non justifié dans le rapport. « Acquis » : règle appliquée, nombre d'arbres par essence.
