# Prompt 02 — Murs de pneus instanciés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : pneus du modèle (`tyrewall.001`, nœuds `tyres_add2` et semblables d'après l'inventaire) remplacés par des `tyre` instanciés et colonnes au loin, couleurs d'origine reprises ; murs de bâches conservés.
- Clé `objects.families` (nom d'image de l'inventaire -> `tyres` ou `tyre_front`) en fragment de lot `fragments/p02.lot.json`.
- Fichiers de départ : `place_objects.py` (`tyre_instances`, familles), `lots/daytona.json` et `lots/road_atlanta.json`, `test_place_objects.py`.
- D'abord un relevé des composantes (dimensions, pas, rangs) : formes hors des piles régulières conservées et comptées. Pneus absents ou en texture seule : le dire, ne rien inventer. Adapter `place_objects.py` si la forme de ce modèle diffère, sans changer le résultat des autres circuits.
- Contrôles : tests Python de `tools/content/trackside/` ; placement lancé deux fois sur une copie hors dépôt : mêmes octets ; écart d'emprise p95 < 0,15 m.
- Critère de sortie : instances, triangles retirés (visé : 80 % des pneus) et formes laissées dans « Acquis ».
