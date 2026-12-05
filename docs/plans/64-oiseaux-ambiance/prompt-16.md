# Prompt 16 — Perchoirs de Road Atlanta

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : `tools/content/wildlife/recipes/road_atlanta.json` et `content/stages/road_atlanta/wildlife.json`.
- Corneilles et étourneaux sur l'herbe, buses et vautours en vol ; 14 à 18 groupes, 200 à 300 oiseaux.
- Fichiers de départ : `tools/content/wildlife/place_birds.py`, `recipes/sebring.json`. Reprendre les réglages retenus à Sebring (« Acquis » 13).
- Ne modifier ni l'outil ni les fichiers d'un autre circuit ; outil insuffisant : `Bloqué (échec : …)`.
- Python seul. Contrôles : outil lancé deux fois (mêmes octets), ses contrôles sans erreur.
- Critère de sortie : fichier produit, nombre de groupes et d'oiseaux dans « Acquis ».
