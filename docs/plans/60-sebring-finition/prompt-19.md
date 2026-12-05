# Prompt 19 — Placement : camping, postes et panneaux

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-bord.md](contrat-bord.md).

- Objectif : `place_dressing.py`, `tools/content/trackside/dressing/sebring.json` et `dressing.json`.
- Contenu : camping de l'infield (tentes, auvents, chaises, barbecues, drapeaux) en grappes irrégulières ; panneaux 300/200/100 avant les gros freinages ; postes de commissaires aux virages ; mâts d'éclairage ; deux ou trois écrans face aux zones de public.
- Terrasse de l'hôtel : chaises et tables aux points `terrace` de `tools/content/trackside/buildings/hotel_t7.points.json`.
- Chargement des deux fichiers par `TracksideField`.
- Contrôles : test Python (zones synthétiques, rejet derrière obstacle, mêmes octets) ; `verify_trackside.gd` étendu à `dressing.json` ; aucun objet à moins de 4 m du bord (contrôle chiffré).
- Critère de sortie : planche `sf-p19` (vues `paddock`, `tour*`, `aerien`) ; instances et `gpu_ms` dans « Acquis ».
