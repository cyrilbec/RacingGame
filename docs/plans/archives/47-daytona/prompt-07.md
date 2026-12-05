# Prompt 07 — Palmiers 3D

Modèle : Sonnet, thinking medium

- Objectif : produire `content/stages/daytona/vegetation.json` à partir des cartes d'arbres du GLB, avec les essences existantes `washingtonia` et `sabal` (et les autres essences déjà modélisées si les cartes les appellent). Aucune nouvelle essence, aucun travail Blender.
- Fichiers de départ : `tools/content/assetto_corsa/extract_card_trees.py` (`SPECIES` ~27, `classify_card` ~166), `vegetation/sebring.json`, `test_extract_card_trees.py`, `content/stages/README.md` « Arbres 3D » (~32-41), `tools/godot/verify_vegetation.gd` (`STAGE` ~9), `tools/verify.ps1` (~400).
- Étapes : inventorier les matériaux d'arbres et de palmiers du GLB ; écrire `vegetation/daytona.json` (`roadCheck` = un matériau d'asphalte du GLB) ; lancer l'extraction avec `--report` et `--sheet` ; contrôler la planche.
- Généralisation du script permise si les clés de config ne suffisent pas, à condition que la sortie de Sebring reste identique (la régénérer et comparer).
- Faire prendre le circuit à `verify_vegetation.gd` en argument (défaut `sebring`) et ajouter le job Daytona dans `verify.ps1`.
- Aucune carte exploitable (palmiers déjà en volume, repère incohérent) : `Bloqué` avec l'inventaire.
- Scénarios d'itération : tests Python `test_extract_card_trees.py` ; `verify_vegetation.gd` pour les deux circuits.
- Critère de sortie : aucun arbre à moins de 1 m du bord de route non justifié dans le rapport ; contrôles verts. « Acquis » : nombre d'arbres par essence. Essai en jeu à demander.
