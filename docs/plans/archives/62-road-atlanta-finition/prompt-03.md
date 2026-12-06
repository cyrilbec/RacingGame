# Prompt 03 — Clôtures, poteaux et glissières

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : grillages nets à toute distance (famille `grillage` : `RATL_FENCE`, `RATL_FENCE2`), poteaux `RATL_FENCE_POLE` (132 k triangles) instanciés (`fence`), glissières `RATL_GUARDRAILS` détaillées (`armco`) ; clôtures en bois (nœuds `Wood_Fence_*`) avec relief.
- Familles d'aspect en fragment `materials_look`, familles d'objets (noms d'images de l'inventaire) en fragment de lot, sur le modèle de `lots/sebring.json`.
- Forme que `place_objects.py` ne prend pas (écart d'emprise p95 ≥ 0,15 m ou composantes hétérogènes) : laissée d'origine et dite ; changement de code voulu : `fragments/p03.demande.md` (propriétaire : 02).
- Panneaux à alpha mélangé posés sur les grillages (colonne `alpha`) : clé `opaque`.
- Aucun code.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`.
- Critère de sortie : matériaux par famille, retenus et écartés dans « Acquis ».
