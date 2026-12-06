# Prompt 03 — Poteaux, clôtures et glissières

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : glissières (`galvanized.001` et semblables) détaillées (`armco`) ; poteaux, clôtures et grillages instanciés (`fence`) ou nets à toute distance (famille `grillage`), d'après l'inventaire.
- D'abord relever par script les composantes de ces matériaux (dimensions, répétition, stations) : choisir la famille d'après le relevé, la dire dans « Acquis ». Triangles par matériau avant et après.
- Familles d'aspect en fragment `materials_look`, familles d'objets (noms d'images de l'inventaire) en fragment de lot, sur le modèle de `lots/daytona.json`.
- Forme que `place_objects.py` ne prend pas (écart d'emprise p95 ≥ 0,15 m ou composantes hétérogènes) : laissée d'origine et dite ; changement de code voulu : `fragments/p03.demande.md` (propriétaire : 02).
- Panneaux à alpha mélangé posés sur les grillages (colonne `alpha`) : clé `opaque`.
- Aucun code. Aucun matériau de ce type dans le modèle : le dire.
- Contrôles : `python -I -m json.tool` sur chaque JSON ; `python -I -m unittest discover -s tools/content/trackside -p "test_*.py"`.
- Critère de sortie : matériaux par famille, instances et triangles retirés, retenus et écartés dans « Acquis ».
