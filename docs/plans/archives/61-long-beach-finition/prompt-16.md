# Prompt 16 — Tribunes, public et paddock

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-outils.md](contrat-outils.md).

- Préalable : fusionner `feature/sebring-finition` (ou `main`) ; `place_dressing.py` ou objets `person_*` absents (plan 60, prompts 19 et 20) : `Bloqué (information manquante : le plan 60 a-t-il fait ses prompts 19 et 20 ?)`.
- Objectif : tribunes remplies (rangées suivant `GrandstandsB2*`), drapeaux animés, tentes et paddock vivants, camions (`VEH_Semi*`, `VEH_RV*`) en famille `vehicule`.
- Placement : étendre `place_dressing.py` d'une zone `"rows"` (départ, arrivée, nombre de rangs, marche, hauteur), tirée de l'inventaire.
- Porte qualité du plan 60 : personnages non crédibles de près : seulement au-delà de 30 m.
- Contrôles : test Python de la zone `rows`. Pas de Godot.
- Critère de sortie : instances dans « Acquis ».
