# Prompt 01 — Références réelles et captures de la vue capot

Modèle : Sonnet, thinking medium

- Objectif : mesurer de vraies vues capot et la vue capot actuelle, puis lister les défauts de rendu. Aucun changement du jeu.
- Références : outil WebSearch (mode standard) pour des vidéos embarquées « bonnet/hood cam » de Porsche 911 GT3 Cup (992), Porsche 911 GT3 R (992) et Mercedes-AMG GT3. Télécharger 1 à 3 miniatures par voiture (`https://i.ytimg.com/vi/<id>/maxresdefault.jpg`) avec `curl` dans un dossier vide du répertoire temporaire, jamais dans le dépôt, puis les regarder (Read). Ne garder que les images où l'on voit le capot depuis une caméra posée dessus.
- Mesures par image, en fraction de la hauteur ou de la largeur : `capot` (bas de l'image → bord avant visible du capot, colonne centrale), `horizon` (haut de l'image → horizon ou point de fuite), `largeur` (largeur visible du capot sur la ligne de son bord avant).
- Captures du jeu : ajouter la vue `capot` à `tools/capture-car-render.ps1` (liste `$views`, l.14) et à `tools/capture_car_render.gd`. Elle reproduit la pose du jeu : position `VehicleView.HoodCameraPosition`, inclinaison 6° vers le bas, FOV vertical 72°. Capturer les trois voitures (`-Vehicle porsche_992_gt3_cup`, `2024_porsche_992_gt3_r`, `mercedes_amg_gt3`), états `propre` et `pluie`, et mesurer les trois fractions de la même façon.
- Défauts de rendu : pour chaque catégorie (reflets qui suivent la voiture, vernis, ombre propre, scintillement ou crénelage du capot, plan proche, saleté), noter `défaut`, `OK` ou `indéterminé`, avec une phrase et le chemin de la capture.
- Livrable : `docs/plans/42-vue-capot/constats-rendu.md`, avec :
  - un tableau des mesures (voiture, source URL, `capot`, `horizon`, `largeur`, puis les mêmes en jeu) ;
  - la liste des défauts ;
  - la mention « référence introuvable » pour une voiture sans image exploitable.
- Scénarios d'itération : aucun (outil seul) ; un seul Godot à la fois.
- Critère de sortie : `constats-rendu.md` rempli pour les trois voitures ; l'outil de capture produit `capot.png`. Acquis : les mesures de référence en une ligne par voiture.
