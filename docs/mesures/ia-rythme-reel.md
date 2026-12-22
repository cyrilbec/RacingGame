# Rythme réel de l'IA contre la pole (chantier IA, branche `feature/ia-rythme-reel`)

Outil : `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-pace-lab <fichier.md> [options]` (`AiPaceLabTool`). Tour de l'IA sur une ligne et des réglages donnés, ventilé par zone contre le tour quasi-statique (QSS) du pilote de référence `LapDriver` (`--lap`, `LAP_QSS_ONLY=1`) et contre le profil de vitesse de la ligne de l'IA. Modèle des adversaires (brosse à 10 éléments, 550 Hz), pneus à 20 °C avec couvertures à mi-fenêtre, 1 tour d'échauffement, 3 tours lancés, couloir `TrackLimits.Curbs` avec étranglements gardés (`--pinches`). Les sorties brutes sont sous `artifacts/ia-rythme-reel/` (hors suivi git).

## 1. Références et circuits

| Couple | Pole réelle | QSS (`LapDriver`) | IA actuelle (contenu) | Écart IA / pole |
|---|---|---|---|---|
| Porsche 992 GT3 Cup, Sebring | 121,667 s (qualification 2023) | 2:00.085 (1,54 g, 279 km/h) | 151,2 s (ligne apprise, 5 tours de validation : 151,13 à 151,69 s) | +24,3 % |
| IndyCar 2026 route, Long Beach | 66,192 s (pole Kirkwood 2025, Grand Prix de 3,167 km) | 1:08.018 (1,45 g + 2,44e-4 v², 300 km/h) | 86,14 s (rythme 0,85) | +30,1 % |
| IndyCar, Sebring | - | 1:45.372 | aucun tour valide | - |

- Le chiffre QSS de 1:08.018 de la tentative précédente est celui de **Long Beach** (le même outil donne 1:45.372 à Sebring avec la même enveloppe). Longueur du couloir de `long_beach` : 3 157 m (631 nœuds de 5 m) pour 3 167 m au Grand Prix officiel : le tracé correspond (écart 0,3 %). Sebring : 5 808 m (1 162 nœuds).
- Le QSS de référence reste **plus lent que la pole de l'IndyCar** (+2,7 %) et plus rapide que celle de la Cup (-1,3 %) : pour tenir « 1 % de la pole » à Long Beach, la voiture simulée devrait battre ce QSS de 1,7 %.
- Les lignes apprises du contenu : Cup/Sebring = rythme de départ 0,588 × coefficients par nœud (moyenne 1,254), soit **0,737 de la vitesse limite de virage en moyenne** ; IndyCar/Long Beach = **ligne centrée, coefficients à 1, rythme 0,85** : la recherche n'a rien trouvé de mieux que le tour régulier (`searchLapSeconds` = `regularLapSeconds` = 86,139 s).

## 2. Le QSS et le pilote existant

- Le QSS est le profil de vitesse de `LapDriver` : ligne de courbure minimale dans la largeur roulable (bord à 0 m, le centre de la voiture peut aller au bord), enveloppe mesurée sur le solveur (accélération et décélération par vitesse, adhérence latérale de base et par v²), ellipse de frottement, pente. L'IA du jeu utilise `SpeedProfile` (même formule) sur **sa** ligne, dans un couloir `Curbs` rétréci de la demi-largeur de la voiture (0,97 m Cup) : ce couloir et la ligne coûtent déjà du temps avant toute question de conduite.
- Il existe bien un pilote qui roule la physique près du QSS : `LapDriver.Calibrate`. Il a la même loi de conduite que `AiDriver` (anticipation de courbure, cap, écart latéral, amortissement du lacet) plus une garde de dérive avant lue dans la télémétrie du solveur, et il apprend un coefficient de vitesse par nœud. Il sert à calibrer la voiture, pas à rouler en course (hors du module IA, lit des données internes du solveur). Mesures de `LapDriver` sur les deux couples : voir § 8.
- Écart de la ligne seule (QSS de la ligne de l'IA à rythme 1 contre QSS de référence) :

| Couple | QSS référence | ligne centrée (couloir Curbs) | ligne de l'optimiseur (Curbs) | ligne de référence recopiée dans le couloir Curbs |
|---|---|---|---|---|
| Cup, Sebring | 120,09 s | 125,19 s (+4,2 %) | - | 136,66 s (le couloir rétréci la déforme) |
| IndyCar, Long Beach | 68,02 s | 74,29 s (+9,2 %) | 72,28 s (+6,3 %) | 77,05 s |

## 3. Ventilation de l'écart de l'IA actuelle (ligne apprise du contenu)

Cup, Sebring (151,69 s au premier tour lancé) : **+31,6 s contre le QSS de référence, dont 26,5 s contre le QSS de sa propre ligne** (profil à rythme 1). Les dix virages perdent 2,0 à 3,8 s chacun, uniformément :

- vitesse minimale en courbe : **74 à 76 % du profil** (104 contre 142 km/h au virage 1, 57 contre 76 km/h à l'épingle 4) ; a_y de 1,0 à 1,3 g contre 1,54 g disponible ;
- freinage : l'IA freine à 1,0-1,7 g (la capacité mesurée est de 1,2 à 1,5 g) ; ses points de freinage ne sont pas en retard (zones de 65 à 280 m comme le QSS), c'est la vitesse d'arrivée qui est basse ;
- sortie : vitesse 60 m après le sommet 80 à 90 % du QSS, gaz moyen de 0,2 à 0,76.

IndyCar, Long Beach, ligne centrée à 0,85 (86,14 s) : **+18,1 s contre le QSS de référence, +11,9 s contre le QSS de sa ligne**. Les huit zones perdent 0,8 à 2,8 s ; vitesse mini à 84 % du QSS partout (le rythme multiplie la limite de virage), vitesse de sortie à 76-90 %.

Cause principale commune : le rythme. L'IA n'est jamais menée à la limite de la voiture parce que **le pilote ne tient pas sa ligne au-delà de 0,75-0,85 du rythme** (sections 4 et 5) ; la recherche hors ligne ne peut donc pas monter les coefficients.

## 4. Expériences

À venir (en cours d'écriture).
