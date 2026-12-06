# Prompt 12 — Outils : contrôle de la flore et remplacement

Modèle : Haiku, thinking medium (code suivant un contrat complet et des tests écrits ; Sonnet si deux tentatives échouent).

Contrats à lire : [contrat-lieux.md](contrat-lieux.md).

- Objectif : écrire `tools/content/check_flore.py` et `tools/content/assetto_corsa/remap_species.py` (fonction `remap_trees(trees, rules, seed)`, interface en ligne de commande du contrat), puis faire appeler `remap_trees` par `extract_card_trees.py` avant l'écriture quand la configuration a une clé `remap`.
- Fichiers de départ : `tools/content/assetto_corsa/extract_card_trees.py` (écriture finale ~l. 336-372, `SPECIES` l. 32). Le sous-agent ne cherche rien d'autre.
- Ne pas modifier `test_check_flore.py`, `test_remap_species.py` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`. Sans clé `remap`, `extract_card_trees.py` doit produire le même fichier qu'avant (`test_extract_card_trees.py` vert).
- Scénarios d'itération : les trois fichiers de test Python.
- Critère de sortie : les trois fichiers de test verts ; commit.
