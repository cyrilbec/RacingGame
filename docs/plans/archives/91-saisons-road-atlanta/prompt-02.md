# Prompt 02 — Normales climatiques des cinq circuits

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-climat.md](contrat-climat.md).

- Objectif : bloc `climate` dans `content/stages/{daytona,sebring,road_atlanta,long_beach,imola_2024}/site.json`, avec les stations et les sources citées.
- Téléchargements (NOAA NCEI, normales italiennes) : `User-Agent` générique, réponses dans un dossier neuf `tools/content/cache/climate/`, extraites par un script `tools/content/climate_normals.py` (rejouable depuis le cache). Ce qui est estimé faute de donnée (brume, trouble) porte une source « estimation » et une explication d'une ligne.
- `tools/content/check_site.py` : contrôle du bloc `climate` (12 valeurs par série, plages plausibles).
- Scénarios : aucun ; `python -I tools/content/check_site.py` rend 0.
- Critère de sortie : cinq blocs complets, cohérents avec les normales publiées (contrôle : `tMax` de juillet à Daytona ≈ 32 °C, `tMin` de janvier à Imola ≈ 0 °C).
