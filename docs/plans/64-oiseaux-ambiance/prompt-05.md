# Prompt 05 — Perchoirs de Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-donnees.md](contrat-donnees.md).

- Objectif : `tools/content/wildlife/place_birds.py --stage <id> --recipe <fichier>` (générique à tout circuit), `recipes/sebring.json`, son test `test_place_birds.py`, `content/stages/sebring/wildlife.json`.
- Recette : graine, espèces avec nombre de groupes et effectif min/max, distance à l'axe [8 ; 30] m, matériaux de sol permis, pente max 20°, survols. Répartition le long de toute la route ; `alternate` à 40–120 m pour la moitié des groupes au sol ; `perch` : sommets d'arbres de `vegetation.json` à moins de 40 m de l'axe (ou crêtes de clôtures de `trackside.json`).
- Contrôles de l'outil : point au contact à 2 cm, hors obstacles, jamais sur la chaussée ni la voie des stands, espacement ≥ 0,3 m ; deux lancements : mêmes octets.
- Sebring : 16 à 20 groupes, 200 à 300 oiseaux, 4 vautours ; au moins 12 groupes à moins de 20 m de l'axe.
- Fichiers de départ : `tools/content/trackside/build_kerbs.py` (lecture de `terrain.bin` et `route.json`), `content/stages/README.md` (« Format physique v1 », « Arbres 3D »). Python seul : ni `dotnet` ni Godot.
- Contrôles : `python -I` sur le test et l'outil.
- Critère de sortie : fichier produit ; « Acquis » : liste des groupes (station, côté, espèce) en 3 lignes au plus.
