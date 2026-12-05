# Prompt 02 — Import : carte sans lumières et Nanite sur le décor

Modèle : Sonnet, thinking low (API Python d'Unreal, noms de propriétés à confirmer par introspection).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-import.md](contrat-import.md).

- Objectif : le projet du worktree n'a pas de `Content/`. Adapter l'import (carte sans acteurs de lumière, Nanite et cartes Lumen sur les maillages du décor), puis importer le contenu.
- Comportement existant touché : la carte importée devient noire tant que le prompt 04 n'a pas ajouté l'éclairage. C'est attendu.
- Fichiers de départ : `tools/unreal/import_content.py`, fonctions `build_map` (l.~93-127) et `main` (l.~326-342) ; `tools/unreal/import-content.ps1`.
- Imports à lancer, l'un après l'autre :
  1. `./tools/unreal/import-content.ps1 -Stage imola_2024 -Vehicle porsche_992_gt3_cup` (obligatoire).
  2. `./tools/unreal/import-content.ps1 -Stage sebring -Vehicle porsche_992_gt3_cup` (à tenter ; un échec se signale dans le compte rendu sans bloquer, les prompts suivants travaillent sur `imola_2024`).
- `import-report.json` est réécrit à chaque import : relever les valeurs d'Imola avant de lancer Sebring.
- Scénarios d'itération : aucun. `./tools/unreal/test.ps1` après l'import d'Imola.
- Critère de sortie : critères du contrat d'import pour `imola_2024` ; ligne `RG_IMPORT rendu imola_2024 : …` relevée dans le compte rendu.
- Acquis à proposer : nombres de maillages avec et sans Nanite, écarts mesurés, état de Sebring, noms exacts des propriétés Python utilisées.
