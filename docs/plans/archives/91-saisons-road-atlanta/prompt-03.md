# Prompt 03 — Phénologie des essences et herbe

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-phenologie.md](contrat-phenologie.md).

- Objectif : `content/vegetation/phenology.json` (19 essences), blocs `phenology` et `grassGreen01` des cinq `site.json`, `tools/content/check_phenology.py`.
- Sources : USA-NPN, PEP725, services de vulgarisation (citer chaque source) ; téléchargements dans `tools/content/cache/phenology/`, avec un `User-Agent` générique.
- Rester fidèle au lieu : en Floride et à Long Beach, changements discrets (persistants, semi-persistants, floraison du jacaranda de mai à juin, pousse printanière du chêne de Virginie en mars).
- Palettes nommées dans `autumnPalette` : celles du contrat de contenu (plan 91) ; `plane_tree` et `lombardy_poplar` nomment `plane_tree` et `lombardy_poplar` (palettes du plan 92).
- Scénarios : aucun ; `python -I tools/content/check_phenology.py` rend 0.
- Critère de sortie : fichiers complets, sources citées.
