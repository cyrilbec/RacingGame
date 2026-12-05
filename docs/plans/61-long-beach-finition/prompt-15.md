# Prompt 15 — Horizon de la ville

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : horizon fermé et crédible : silhouettes d'immeubles lointaines (volumes générés à vitrage simple), arbres au loin en imposteurs, bord de mer sans coupure nette.
- Données : `dressing.json` (objets `tower_far` : 4 variantes, 60 triangles au plus) par `dressing/long_beach.json` ; aucune tour devant un bâtiment existant.
- Contrôles : `verify_trackside.gd` ; vues `horizon`, `aerien`, `facades`.
- Critère de sortie : planche `lb-p15` ; `gpu_ms` dans « Acquis ».
