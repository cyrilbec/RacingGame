# Prompt 15 — Horizon et massifs

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-outils.md](contrat-outils.md).

- Préalable : fusionner `feature/sebring-finition` (ou `main`) ; `place_dressing.py` et `place_undergrowth.py` absents (plan 60, prompts 19 et 23) : `Bloqué (information manquante : le plan 60 a-t-il fait ses prompts 19 et 23 ?)`.
- Horizon : silhouettes d'immeubles lointaines (objets `tower_far` : 4 variantes, 60 triangles au plus, `dressing/long_beach.json`), arbres au loin en imposteurs, bord de mer sans coupure ; aucune tour devant un bâtiment existant.
- Massifs : buissons (`scrub`, `saw_palmetto`) par `place_undergrowth.py`, entrées ajoutées à `vegetation.json` sans changer les existantes.
- Fichiers propres : `dressing/long_beach_horizon.json` si le format le permet (le prompt 16 écrit en parallèle).
- Contrôles : tests Python ; deux passes : mêmes octets. Pas de Godot.
- Critère de sortie : instances dans « Acquis ».
