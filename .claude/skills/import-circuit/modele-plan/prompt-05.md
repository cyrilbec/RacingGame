# Prompt 05 — Arbres 3D

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md).

1. Inventorier les matériaux de végétation du GLB : cartes (à remplacer) ou arbres déjà en 3D (à garder) (R50 à R54).
2. Aucune carte gênante : le documenter avec les vues à l'appui ; l'étape 3 s'applique quand même ; aucune végétation 3D du tout (ex. circuit sans `vegetation.json`) : la poser avec `place_undergrowth.py` et les essences du lieu.
3. **Flore du lieu réel** (obligatoire, même sans carte gênante) : établir dans `contexte.md` la liste des essences dominantes autour du circuit réel (pays, région, climat ; sources libres, photos du circuit) et la comparer à `content/vegetation/species.json`. Une essence dominante absente du registre est **générée** avant l'extraction, selon « Méthode d'ajout d'une essence » de `content/vegetation/README.md` (photos libres dans `<dépôt>-ressources/references/arbres/<id>/`, module `species/<id>.py`, GLB et imposteurs, entrée ajoutée **à la fin** de `species.json`, jamais de réordonnancement), un sous-agent par essence (`sonnet`, medium), en parallèle (fichiers distincts, une seule instance de Blender à la fois). Jamais d'essence d'une autre région en remplacement (palmiers de Floride en Californie, chênes de plaine côtière en Piémont, etc.) ; une essence proche mais non identique n'est acceptée que pour une espèce voisine du même genre, décision écrite dans `contexte.md`.
4. Écrire `tools/content/assetto_corsa/vegetation/{ID}.json` d'après le précédent le plus proche, l'ajouter à la recette (`vegetation`), lancer `extract_card_trees.py --stage content/stages/{ID} --config <fichier> --report <json> --sheet <png>`.
   Dans `cardSpecies` / `cardRegions`, n'affecter aux cartes que des essences de cette liste, dans des proportions proches de la réalité (essence emblématique dominante).
   La nouvelle essence est ajoutée à la table `ALLOWED` de `tools/content/check_flore.py` (pour le circuit), sans réordonner ; le prompt 05 de l'import ajoute son circuit à cette table.
5. Vérifier la planche d'essences, le nombre d'arbres, V6 (`python -I tools/content/check_flore.py --stage {ID}` OK), puis refaire la cuisson des hauteurs (`./tools/godot/bake-far-height.ps1 -Stage {ID}`) et les captures.

Réussi si : essences du lieu toutes présentes au registre et seules utilisées (comptes par essence dans le rapport), V6 vert, lignes 4 et 10 de la liste visuelle sans `non`, ou décision justifiée.
