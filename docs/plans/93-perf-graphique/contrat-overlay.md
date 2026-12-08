# Contrat — overlay de performances

Lu par les prompts 01, 02, 03.

- Clé d'option : `render.perf_overlay`, booléen, groupe `render`, défaut `false`, libellé lanceur « Performances graphiques · afficher ».
- Lecture côté client : par la même voie que les autres options de groupe `render` déjà exposées par l'hôte (à confirmer en prompt 01 ; le nom du champ de lecture est noté dans « Acquis »).
- Champs affichés, dans cet ordre, une ligne chacun :
  - `Image  <x,x> ms` : temps d'image moyen sur 1 s, en millisecondes, une décimale.
  - `FPS  <n>` : entier, moyenne sur 1 s.
  - `CPU  <x,x> ms` puis `GPU  <x,x> ms` : seulement si le moteur les expose ; sinon la ligne affiche `n/d`.
- Aucun champ n'est ajouté au contrat hôte. Les valeurs sont mesurées par le client.
- Overlay coin haut-gauche, police monospace, fond semi-transparent ; invisible quand l'option est `false`.
