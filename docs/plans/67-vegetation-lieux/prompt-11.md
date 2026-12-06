# Prompt 11 — Tests de la flore et du remplacement

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-lieux.md](contrat-lieux.md).

- Objectif : écrire, avant le code, `tools/content/test_check_flore.py` et `tools/content/assetto_corsa/test_remap_species.py` (même style que `test_extract_card_trees.py`, exécutés par `python -I`), qui échouent tant que `check_flore.py` et `remap_species.py` n'existent pas.
- `test_remap_species.py` : arbres synthétiques de `contrat-lieux.md` (liste de 1 000 arbres `laurel_oak`, règle Long Beach) : proportions finales à ±4 points des poids, `x`, `y`, `z`, `yawDeg`, `rMaxM` inchangés, `heightM` dans `[0,6 ; 1,25] × hauteur type`, idempotence (deuxième passage identique), résultat identique sur deux exécutions, `maxHeightM` respecté (washingtonia de 16 m inchangé).
- `test_check_flore.py` : un circuit factice avec une essence interdite (code 1, ligne `circuit : essence : nombre`), puis autorisée (code 0), et essence absente de `species.json` (code 1).
- Fichiers de départ : `tools/content/assetto_corsa/test_extract_card_trees.py` (modèle), `content/vegetation/species.json`.
- Ne pas écrire `check_flore.py` ni `remap_species.py`. Scénarios d'itération : ces deux fichiers, rouges pour la bonne raison (module absent).
- Critère de sortie : les deux fichiers s'exécutent et échouent uniquement sur l'import du module manquant ; commit.
