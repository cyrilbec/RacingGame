# Prompt 03 — Poteaux, clôtures et glissières

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : `barr_dayt_poles_diff` (1,08 M triangles, 19 % du GLB) relevé puis instancié (`fence`) ou allégé ; glissières `barr_dayt_guardrail_*` (0,64 M) détaillées (`armco`) ; cordes `barr_dayt_rope_diff` (0,11 M) et grillages `*chainlink*`, `squarefence`, `bldg_dayt_grandstand_fence_*` nets à toute distance (famille `grillage`).
- D'abord relever par script les composantes de `barr_dayt_poles_diff` (dimensions, répétition, stations) : poteaux de clôture, de mur ou de gradins ? Choisir la famille d'après le relevé, la dire dans « Acquis ».
- Familles d'aspect en fragment `materials_look`, familles d'objets (noms d'images de l'inventaire) en fragment de lot, sur le modèle de `lots/road_atlanta.json`.
- Forme que `place_objects.py` ne prend pas (écart d'emprise p95 ≥ 0,15 m ou composantes hétérogènes) : laissée d'origine et dite ; changement de code voulu : `fragments/p03.demande.md` (propriétaire : 02).
- Panneaux à alpha mélangé posés sur les grillages (colonne `alpha`) : clé `opaque`.
- Aucun code.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`.
- Critère de sortie : matériaux par famille, instances et triangles retirés, retenus et écartés dans « Acquis ».
