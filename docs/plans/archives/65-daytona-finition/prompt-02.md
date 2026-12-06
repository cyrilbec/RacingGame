# Prompt 02 — Murs de pneus instanciés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : pneus `co_tire_002_diff` (0,23 M triangles) et piles `barr_twall_stack_1x3` / `co_twall_belt_001_diff` remplacés par des `tyre` instanciés et colonnes au loin, couleurs d'origine reprises ; murs de bâches conservés.
- Clé `objects.families` (nom d'image de l'inventaire -> `tyres` ou `tyre_front`) sur tout le circuit, en fragment de lot.
- Fichiers de départ : `place_objects.py` (`tyre_instances`, familles), `lots/road_atlanta.json` et `lots/sebring.json`, `test_place_objects.py`.
- D'abord un relevé des composantes (dimensions, pas, rangs) : formes hors des piles régulières conservées et comptées. Adapter `place_objects.py` si la forme de ce mod diffère, sans changer le résultat de Sebring, Long Beach ni Road Atlanta.
- Contrôles : tests Python de `tools/content/trackside/` ; placement lancé deux fois sur une copie hors dépôt : mêmes octets ; écart d'emprise p95 < 0,15 m.
- Critère de sortie : instances, triangles retirés (visé : 80 % des pneus) et formes laissées dans « Acquis ».
