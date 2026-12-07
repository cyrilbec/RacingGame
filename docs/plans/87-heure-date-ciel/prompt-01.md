# Prompt 01 — Données de site des cinq circuits

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-site.md](contrat-site.md).

- Objectif : `content/stages/<id>/site.json` pour `daytona`, `sebring`, `road_atlanta`, `long_beach`, `imola_2024`, avec un nord recalé sur OpenStreetMap.
- À écrire : `tools/content/site_orientation.py` et `tools/content/check_site.py` (contrat), cache GeoJSON versionné dans `tools/content/cache/osm/`. Python sans dépendance hors `numpy` (déjà utilisé par `tools/content` si présent ; sinon pur Python).
- Coordonnées : partir du tableau du contrat, les corriger d'après le tracé OSM (centre du tracé) ; altitude d'après une source publique citée dans `sources`.
- Fichiers de départ : `content/stages/<id>/route.json` (ligne médiane), `content/stages/<id>/attribution.json` (pour le nom du circuit). Ne rien chercher d'autre.
- Contrôle de cohérence à consigner dans le compte rendu : direction de la ligne droite des stands de chaque circuit, en relèvement, comparée à l'image satellite (OSM) ; écart > 10° = `Bloqué (échec : nord)`.
- Scénarios : aucun ; `python -I tools/content/check_site.py` doit rendre 0.
- Critère de sortie : cinq `site.json`, `fitResidualM` ≤ 15 partout, outils rejouables sans réseau depuis le cache.
