# Prompt 06 — Étalonnage par circuit

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-contenu-autres.md](contrat-contenu-autres.md).

- Objectif : ajouter `--site` à `tools/content/check_phenology.py` (bornes de discrétion du contrat, évaluées jour par jour sur l'année avec les formules de `SeasonModel` du plan 91, réécrites en Python) et corriger les données (`phenology.json`, blocs `phenology` et `grassGreen01` des `site.json`) jusqu'à ce qu'il rende 0, en reprenant les retours de l'essai du plan 91.
- Ne modifier ni le code C# ni les scénarios.
- Scénarios : `RG_ONLY=ciel : saisons|vue du ciel`.
- Critère de sortie : `python -I tools/content/check_phenology.py --site` rend 0, contrôles verts.
