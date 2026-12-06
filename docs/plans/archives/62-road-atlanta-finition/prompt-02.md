# Prompt 02 — Murs de pneus instanciés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : piles du matériau `tire_stack` (1,06 M triangles, 37 % du GLB) remplacées par `tyre` instanciés et colonnes au loin, couleurs d'origine reprises ; les bâches `tire_cover` restent.
- Clé `objects.families` (nom d'image de l'inventaire -> `tyres` ou `tyre_front`) sur tout le circuit, en fragment de lot.
- Fichiers de départ : `place_objects.py` (`tyre_instances` ~111, familles ~228 et ~429), `lots/sebring.json`, `test_place_objects.py`.
- D'abord un relevé des composantes (dimensions, pas, rangs) : formes hors des piles régulières conservées et comptées. Adapter `place_objects.py` si la forme de ce mod diffère (soudure, pneus fusionnés), sans changer le résultat de Sebring ni de Long Beach.
- Contrôles : tests Python de `tools/content/trackside/` ; placement lancé deux fois sur une copie hors dépôt : mêmes octets ; écart d'emprise p95 < 0,15 m.
- Critère de sortie : instances, triangles retirés (visé : 80 % de `tire_stack`) et formes laissées dans « Acquis ».
