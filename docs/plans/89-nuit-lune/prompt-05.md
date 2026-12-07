# Prompt 05 — Éclairage réel des circuits

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md).

- Objectif : `night_lights.json` pour `daytona`, `sebring`, `road_atlanta`, `long_beach`, `imola_2024`, et `tools/content/check_night_lights.py`.
- Méthode du contrat ; requêtes OSM par Overpass avec `User-Agent` générique, réponses mises en cache dans `tools/content/cache/osm/` ; positions converties par `content/stages/<id>/site.json`.
- Panneaux et fenêtres : expressions de noms de matériaux tirées de `content/stages/<id>/materials.json` et des noms de matériaux du GLB (`dressing.json`, `horizon.json` à Long Beach) ; ne pas ouvrir les GLB.
- Chaque fichier cite ses sources ; ce qui est estimé faute de source est marqué `"estimated": true`.
- Scénarios : aucun ; `python -I tools/content/check_night_lights.py` rend 0.
- Critère de sortie : cinq fichiers, plafonds tenus, sources citées.
