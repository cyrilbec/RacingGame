# Prompt 16 — Tribunes, public et paddock

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tribunes remplies (`person_*` du plan 60, rangées suivant `GrandstandsB2*`), drapeaux animés, tentes et paddock vivants, camions (`VEH_Semi*`, `VEH_RV*`) bien éclairés (famille `vehicule`).
- Placement : étendre `place_dressing.py` d'une zone `"rows"` (points de départ et d'arrivée, nombre de rangs, marche et hauteur), relevée sur images.
- Porte qualité du plan 60 : si les personnages ne sont pas crédibles de près, seulement au-delà de 30 m.
- Contrôles : test Python de la zone `rows` ; `verify_trackside.gd` ; vues `tribunes`, `depart`, `stand`.
- Critère de sortie : planche `lb-p16` ; instances et `gpu_ms` dans « Acquis ».
