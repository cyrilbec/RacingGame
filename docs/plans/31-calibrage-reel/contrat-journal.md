# Contrat — journal du chantier

Lu par les prompts 07 à 21, complété par les prompts 07 à 19. Mémoire commune du plan : l'index ne garde qu'une ligne courte par prompt. Ajouter des lignes en fin de section ; ne jamais réécrire ni supprimer une ligne existante. Commité par le prompt qui l'écrit.

Abréviations de voiture : `GT3R` = `2024_porsche_992_gt3_r`, `AMG` = `mercedes_amg_gt3`, `CUP` = `porsche_992_gt3_cup`.

## Écarts de départ (prompt 07)

Dix plus grands écarts par voiture ; tableau complet dans `mesures-depart.md`.

| Voiture | Cible | Mesure | Bande | Confiance |
|---|---|---|---|---|
| GT3R | E6 masse en ordre de course | 1293 kg (sortie « masse roulante ») : +0,4 % | 1212–1288 kg | sourced |
| GT3R | P1 QSS Imola sec | 101,09 s (OK) | 99–103 s | sourced |
| GT3R | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| GT3R | W9 pluie H3, ratio frein 220/80 | 0,954 (OK) | 0,70–0,96 | sourced |
| GT3R | W10 pluie H4, ratio frein 220/80 | 0,693 (OK) | 0,40–1,20 | sourced |
| GT3R | W11 slick H3, ratio frein 150/80 | 0,818 (OK) | 0–0,82 | sourced |
| GT3R | W15 pluie / slick sur sec, lat | 0,853 (OK) | 0,75–0,90 | sourced |
| GT3R | L2 chute latérale | 0,845 : −4,0 % | 0,88–0,98 | estimate |
| GT3R | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| GT3R | L10 angle de volant à 2α_pic | 140° : +133 % | 10–60 ° | estimate |
| AMG | E6 masse en ordre de course | 1329 kg (sortie « masse roulante ») : +0,5 % | 1246–1323 kg | sourced |
| AMG | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| AMG | W9 pluie H3, ratio frein 220/80 | 0,899 (OK) | 0,70–0,96 | sourced |
| AMG | W10 pluie H4, ratio frein 220/80 | 0,70 (OK) | 0,40–1,20 | sourced |
| AMG | W11 slick H3, ratio frein 150/80 | 0,809 (OK) | 0–0,82 | sourced |
| AMG | W15 pluie / slick sur sec, lat | 0,840 (OK) | 0,75–0,90 | sourced |
| AMG | L2 chute latérale | 0,844 : −4,1 % | 0,88–0,98 | estimate |
| AMG | L3 pic de Mz / dérive au pic | 0,344 : −1,7 % | 0,35–0,65 | estimate |
| AMG | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| AMG | L10 angle de volant à 2α_pic | 149° : +148 % | 10–60 ° | estimate |
| Cup | E6 masse en ordre de course | 1377 kg (sortie « masse roulante ») : +6,1 % | 1222–1298 kg | sourced |
| Cup | W8 pluie H2, ratio frein 220/80 | 1,06 (OK) | 0,80–1,10 | sourced |
| Cup | W9 pluie H3, ratio frein 220/80 | 0,863 (OK) | 0,70–0,96 | sourced |
| Cup | W10 pluie H4, ratio frein 220/80 | 1,15 (OK) | 0,40–1,20 | sourced |
| Cup | W11 slick H3, ratio frein 150/80 | 0,721 (OK) | 0–0,82 | sourced |
| Cup | W15 pluie / slick sur sec, lat | 0,832 (OK) | 0,75–0,90 | sourced |
| Cup | L2 chute latérale | 0,846 : −3,9 % | 0,88–0,98 | estimate |
| Cup | L6 glissement au pic traction | 0,150 : +7,1 % | 0,07–0,14 | estimate |
| Cup | L10 angle de volant à 2α_pic | 157° : +162 % | 10–60 ° | estimate |

## Retouches

Une ligne par levier modifié.

| Prompt | Voiture | Étape | Levier | Avant → après | Cible : mesure avant → après | Source de la valeur |
|---|---|---|---|---|---|---|
| 08 | GT3R | 1 | `massComponents[chassis].massKg` | 1170 → 1160 | E6 1293 → 1283 kg | fiche Porsche, stuttcars.com (1250 kg BoP, pilote compris) |
| 08 | GT3R | 2 | `gearbox.efficiency` | 0,94 → 0,96 | E1 4,01 → 3,96 s | estimation (boîte à crabots) |
| 08 | GT3R | 2 | `gearbox.finalDriveRatio` | 3,85 → 4,00 | E1 3,96 → 3,89 s ; pointe 269 → 260 km/h | estimation (pont non publié) |
| 08 | GT3R | 2 | `gearbox.forwardRatios[5]` | 1,080 → 1,030 | pointe 260 → 272 km/h | estimation (6e non publiée) |

## Changements du solveur

| Prompt | Fichier, symbole | Loi et source | Clé de manifeste | Preuve (cible, mesures aux deux bornes) |
|---|---|---|---|---|

## Cibles contestées

| Prompt | Voiture | Cible | Mesure | Fait qui la contredit |
|---|---|---|---|---|

## Écarts restants et renvois

Écart laissé par un prompt, avec le prompt qui doit le reprendre (16 circuit, 19 fermeture).

| Prompt | Voiture | Cible ou contrôle | Mesure | Renvoi |
|---|---|---|---|---|

## Essais en jeu

| Date | Voiture | Manœuvre | Constat de l'utilisateur | Suite donnée |
|---|---|---|---|---|
