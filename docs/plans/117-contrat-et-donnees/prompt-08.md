# Prompt 08 — Schémas des spéciales (2/2)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : schémas des types restants de `content/stages/<id>/` (`night_lights`, `obstacles`, `ribbons`, `road_materials`, `route`, `site`, `slabs`, `stage`, `trackside`, `trackside_physics`, `vegetation`, `wallfoot`, `wildlife`) ; plus aucune mention « schéma à venir » : un type sans schéma devient une erreur du validateur.
- Fichiers de départ : `tools/content/validate_content.py` ; les fichiers des 4 spéciales ; `tools/content/check_flore.py`, `check_vegetation_wind.py`, `check_phenology.py`, `check_night_lights.py`, `check_site.py` ; générateurs de `trackside*.json` dans `tools/content/trackside/` (format écrit).
- Même règle de rédaction qu'au prompt 06 ; relâchements notés.
- Scénarios d'itération : `python -I tools/content/validate_content.py` et `--self-test`.
- Critère de sortie : les deux réussissent, aucun type sans schéma ; Acquis : relâchements ou « aucun ».
