# Chantier « essais en jeu des surfaces hors piste » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- Plan 03 (surfaces hors piste) fusionné dans `main` (`d332a90`) après une validation complète verte. Les essais en jeu n'ont pas été faits : sensation dans les bacs de gravier et de sable, retour de force et audio par surface, rendu des débris.
- Références headless de la Porsche 992 depuis 150 km/h en roue libre : gravier 110 m (0,69 g), z max 0,041 m ; sable 84 m. Le fond plat (environ 4 cm) porte sur le gravier dès 0,035 m d'enfoncement.
- Valeurs du sol réglées à la validation du plan 03 : terme inertiel `soilInertiaCoefficient` (gravier 0,15, sable 0,4), bulldozing 70 (gravier) et 30 (sable), module du gravier 600 kN, allègement en vitesse du sable 100 m/s. Ce sont des estimations, à confirmer en jeu.
- Le client ne sait que rejouer un `.rgreplay` (`--replay`) ; il n'enregistre pas les sessions conduites. `ReplayRecorder` existe dans `RacingGame.Session`.
- Le client n'a pas d'option de départ ailleurs qu'au départ du circuit (seules options : `--replay`, `--controls-simulator`).
- Dégagement de sable déjà parcouru par `ImolaScenarios` : de (295,9 ; 509,0) à (306,6 ; 516,4), séquence asphalte, vibreur, herbe, sable.
- En Debug, publier la grille de gomme d'Imola (1,26 M cellules) coûte environ 25 ms toutes les 0,25 s ; `verify_ffb_ui.gd` est sensible à ce budget.

## Décisions

- 2026-11-28 : départs à l'arrêt, 200 à 300 m avant la zone, plutôt qu'une vitesse initiale : `ResetVehicle` ne prend pas de vitesse, et la manœuvre d'entrée fait partie de l'essai.
- 2026-11-28 : relevés par re-simulation des replays en headless plutôt que par une trace écrite par le client : déterministe, sans coût sur le fil physique, et réutilisable pour d'autres essais.
- 2026-11-28 : herbe mouillée hors périmètre, à essayer après le plan 15 (pluie).
- 2026-11-28 : prompt 05 seul à pouvoir modifier des valeurs physiques, FFB ou audio, et seulement d'après des notes et des chiffres.
