# Pilote à la limite : couples générés

Révisions : sonde 1, optimiseur 1, pilote 6.

| Circuit | Véhicule | Cran | Meilleur (10 tours) | Moyenne | Meilleur à pneus chauds | Ancien | Écart à l'ancien | Pole | Écart à la pole | Pluie | Parts | Raison du repli | Durée du calcul |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| daytona | 2024_porsche_992_gt3_r | affiné | 112.182 | 113.018 | 112.949 | 118.537 | -5.4 % | - | - | validée | (0.92 ; 0.65 ; 1 ; 0.6) | - | n/d |
| daytona | indycar_2026_road | historique | - | - | - | - | - | - | - | - | - | perte (fuel) au tour 8 nœud 814 [révisions 1.1.6 physique 87dd9c167a4c enveloppe 431091a66f86 circuit b1bcc3aa96bf] | n/d |
| daytona | mercedes_amg_gt3 | affiné | 108.842 | 109.902 | 109.140 | - | - | - | - | validée | (0.9 ; 0.65 ; 1 ; 0.6) | - | n/d |
| daytona | porsche_992_gt3_cup | affiné | 109.423 | 110.805 | 110.547 | - | - | - | - | validée | (0.985 ; 0.64 ; 1 ; 0.591) | - | n/d |
| long_beach | 2024_porsche_992_gt3_r | affiné | 79.420 | 80.259 | 79.449 | 88.298 | -10.1 % | - | - | validée | (0.887 ; 0.64 ; 1 ; 0.69) | - | n/d |
| long_beach | indycar_2026_road | affiné | 71.919 | 72.131 | 72.087 | 85.731 | -16.1 % | 66.192 | +8.9 % | validée | (0.92 ; 0.72 ; 1 ; 0.72) | - | n/d |
| long_beach | mercedes_amg_gt3 | optimisé | 81.665 | 81.914 | 81.713 | 87.196 | -6.3 % | - | - | non validée | (0.85 ; 0.6 ; 1 ; 0.5) | - | n/d |
| long_beach | porsche_992_gt3_cup | optimisé | 85.153 | 85.437 | 85.170 | 89.853 | -5.2 % | - | - | validée | (0.85 ; 0.6 ; 1 ; 0.5) | - | n/d |
| road_atlanta | 2024_porsche_992_gt3_r | affiné | 81.971 | 83.906 | 82.502 | 88.942 | -7.8 % | - | - | validée | (0.9 ; 0.65 ; 1 ; 0.6) | - | n/d |
| road_atlanta | indycar_2026_road | affiné | 71.191 | 71.517 | - | - | - | - | - | validée | (0.955 ; 0.64 ; 1 ; 0.69) | - | n/d |
| road_atlanta | mercedes_amg_gt3 | affiné | 80.452 | 82.268 | 80.729 | - | - | - | - | validée | (0.9 ; 0.72 ; 1 ; 0.7) | - | n/d |
| road_atlanta | porsche_992_gt3_cup | affiné | 83.072 | 84.810 | 83.153 | - | - | - | - | validée | (0.892 ; 0.631 ; 1 ; 0.582) | - | n/d |
| sebring | 2024_porsche_992_gt3_r | historique | - | - | - | 133.372 | - | - | - | - | - | perte (offline) au tour 4 nœud 1065 [révisions 1.1.6 physique 526c87b7f2dc enveloppe 0365ca462713 circuit 8686cf2cb441] | n/d |
| sebring | indycar_2026_road | historique | - | - | - | - | - | - | - | - | - | perte (fuel) au tour 8 nœud 754 [révisions 1.1.6 physique 87dd9c167a4c enveloppe 431091a66f86 circuit 8686cf2cb441] | n/d |
| sebring | mercedes_amg_gt3 | affiné | 120.982 | 122.755 | 122.182 | 132.203 | -8.5 % | - | - | validée | (0.92 ; 0.72 ; 1 ; 0.6) | - | n/d |
| sebring | porsche_992_gt3_cup | affiné | 122.091 | 122.733 | 122.432 | 151.127 | -19.2 % | 121.667 | +0.6 % | validée | (0.941 ; 0.631 ; 1 ; 0.679) | - | n/d |

Ajustements après la génération : IndyCar à Long Beach revenu au bloc précédent, validé sous la pluie (le bloc reconstruit tournait en 71,740 s mais n'était pas validé). IndyCar à Daytona : aucun fichier livré (carburant épuisé au 8e tour), le jeu calcule son bloc au chargement.
