# Prompt 05 — Arbres 3D

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

1. Inventorier les matériaux de végétation du GLB : cartes (à remplacer) ou arbres déjà en 3D (à garder) (R50 à R54).
2. Aucune carte gênante : le documenter avec les vues à l'appui, `Fait`.
3. Sinon écrire `tools/content/assetto_corsa/vegetation/road_atlanta.json` d'après le précédent le plus proche, l'ajouter à la recette (`vegetation`), lancer `extract_card_trees.py --stage content/stages/road_atlanta --config <fichier> --report <json> --sheet <png>`.
4. Vérifier la planche d'essences, le nombre d'arbres, V6, puis refaire la cuisson des hauteurs (`./tools/godot/bake-far-height.ps1 -Stage road_atlanta`) et les captures.

Réussi si : V6 vert, lignes 4 et 10 de la liste visuelle sans `non`, ou décision justifiée.
