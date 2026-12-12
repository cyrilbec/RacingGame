# Prompt 07 — Schémas des spéciales (1/2)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : schémas des types de `content/stages/<id>/` de `acoustics` à `materials_look` dans l'ordre alphabétique (`acoustics`, `attribution`, `dressing`, `horizon`, `kerbs`, `materials`, `materials_look`), et retrait de leur mention « schéma à venir » dans `TYPES`.
- Fichiers de départ : `tools/content/validate_content.py` (table `TYPES`) ; les fichiers des 4 spéciales de chaque type ; contrôles existants qui décrivent un format : `tools/content/check_site.py`, `check_night_lights.py`, `check_recipes.py` ; `src/RacingGame.Frontend/Scene/StageVocabulary.cs` (vocabulaire fermé de `materials_look` : les `enum` du schéma reprennent ses valeurs).
- Même règle de rédaction qu'au prompt 06 ; relâchements notés.
- Scénarios d'itération : `python -I tools/content/validate_content.py` et `--self-test`.
- Critère de sortie : les deux réussissent ; Acquis : relâchements ou « aucun ».
