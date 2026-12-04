# Porsche 911 GT3 R (992) 2024

## Références constructeur

La fiche de lancement de la génération 992 indique une masse d’environ 1 250 kg selon la Balance of Performance, une longueur de 4,619 m, des largeurs hors tout de 2,039 m à l’avant et 2,050 m à l’arrière, et un empattement de 2,507 m. Le six-cylindres à plat atmosphérique de 4,194 L entraîne les roues arrière par une boîte séquentielle à six rapports avec différentiel autobloquant. Le régime maximal est de 9 250 tr/min et la puissance annoncée est d’environ 416 kW. [Fiche Porsche Motorsport](https://newsroom.porsche.com/en/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29201.html)

## Modèle et réglages RacingGame

#### Modèle et GLB

- Le GLB a été réorienté vers `-Z` et remis à l’échelle. Ses textures sont intégrées. Après normalisation à 4,619 m de long, il mesure environ 1,985 m de large et 1,214 m de haut. Les voies de 1,627 m à l’avant et 1,600 m à l’arrière viennent des moyeux du GLB. L’empattement visuel de 2,438 m est ajusté à la valeur constructeur par la vue commune.
- Les deux rétroviseurs de portière du GLB (`MIRROR_L`, `MIRROR_R`, dont les noms sont inversés par rapport au repère : le conducteur est à gauche, X < 0) sont de vrais miroirs en vue intérieure (un `SubViewport` de 320 px de haut chacun, œil réfléchi par le plan de la face). Le rétroviseur central (`MIRROR_C_327`) est lui aussi un vrai reflet (`visual.centerMirrorMode: "mirror"`, orientation du maillage conservée, pas de réglage) : il montre l’habitacle arrière et l’arceau (la lunette arrière est obstruée dans le modèle, la piste n’y apparaît pas) ; `"camera"` le remplacerait par un écran de caméra arrière. Les trois sont sur la couche visuelle 2. Hors vue intérieure, le matériau d’origine est conservé. « Regarder derrière » place la caméra juste derrière l’aileron, à hauteur de toit.
- Le harnais (`CINTURE_ON_106`, un seul maillage) est animé par shader : sangles d’épaule suivant le buste, ceinture ventrale fixe ; amplitudes et raideurs sont des **hypothèses**.
- Le filet de vitre (`porsche_992_gt3_r_net_107`) est animé par shader : bords fixes, centre qui fléchit de quelques millimètres (filet tendu) selon les accélérations, avec une ondulation sur les chocs ; fréquences, amortissement et débattements sont des **hypothèses** (non mesurées).
- La lunette arrière est rendue transparente dans le GLB : ses triangles (`INT_Windows_225`, vitrage extérieur `porsche_992_gt3_r_exterior_SUB6_56`, bandeau noir de `EXT_Banner`) forment une primitive à part, au matériau `REAR_GLASS_CLEAR` (alpha 0,04). Elle masquait la vue du rétroviseur central. Un GLB réexporté depuis la source doit refaire cette coupe.
- Une peluche capybara (`props/capybara_plush.glb`, environ 6,6 × 3,6 cm, pelage en poils bruns roux) est suspendue par un fil court (longueur 9 cm jusqu’au centre de la peluche) sous le rétroviseur central (`MIRROR_C_327`, `visual.nodes.centerMirror`). Elle est purement visuelle et se désactive avec `visual.keychain.enabled: false` dans `vehicle.json`.

#### Essuie-glace central

- L’essuie-glace central (`WIPER_329`, balai et bras) est commandé par un moteur (`visual.wipers` de `vehicle.json`, marqueurs `WiperPivot` et `WiperMotor` de `model.tscn` ; pivot au bas du pare-brise, z ≈ −1,14 dans le GLB, vitre inclinée d’environ 28°) : balai unique de 0,89 m, amplitude **−30°** (côté conducteur) déduite de la géométrie du GLB (le rubber reste dans l’enveloppe du pare-brise jusqu’à 31,5° à gauche, 27,5° à droite). Modes `Off`, `Intermittent`, `Low`, `High`, « un balayage ». À l’arrêt (`Off`) il reste passif : il se soulève sous la portance (≈ 9° à 300 km/h), dévie en dérapage ou en virage et vibre à haute vitesse. **Hypothèses** (non mesurées sur la voiture réelle) : 45 cycles/min en `Low`, 65 en `High`, pause intermittente de 4 s
  - moteur à 3 000 tr/min à vide en `High`, couple de calage = 2,5 × la charge nominale, 18 A au calage, 1 A à vide
  - caoutchouc sur verre sec : μ statique 1,0, μ dynamique 0,7
  - précharge 10 N, rayon effectif 0,57 m
  - son : bruit de frottement centré à 2 kHz, sifflement à 9 dents, bourdonnement ∝ courant, passe-bas moteur 800 Hz
  - la précharge, les raideurs, les gains et tous les niveaux sont à valider (les niveaux, à l’écoute).

#### Roues et pneus

- Les quatre groupes contiennent chacun un pneu, une jante et un disque animés. Les étriers suivent le braquage et la suspension. Les variantes de jantes dupliquées sont absentes de la scène. Le bandeau stop arrière `B0` utilise `BrakeLamps`. Le feu de pluie central du pare-chocs et les optiques de position conservent leurs matériaux.
- Les rayons visuels des pneus sont d’environ 0,330 m à l’avant et 0,341 m à l’arrière. Le rayon visuel commun en prend la moyenne. La physique utilise un rayon commun de 0,3475 m, calculé à partir des diamètres nominaux de 680 et 710 mm des pneus Porsche 30/68-18 et 31/71-18.

#### Moteur et aides

- La courbe de couple est estimée pour atteindre environ 416 kW dans la zone haute du régime. Les rapports, l’étagement des passages, la répartition des masses, l’inertie, le centre de gravité, la direction, les freins, les suspensions, la traînée et les réglages des pneus sont des estimations de simulation. La capacité de 86 kg est une approximation pour 117 L d’essence.
- Les pneus utilisent le modèle à brosses. Sur sec, la saturation est à 8° de dérive, κ* vaut 0,16 au freinage et 0,15 en motricité, et la chasse pneumatique est de 34 mm. Sur mouillé, la saturation est à 6° et la relaxation de carcasse reste à 0,27 m. Le couple de direction est un couple d’alignement pur (38 N·m au pic en virage rapide, 41 N·m au tour d’Imola) : le poids, l’amortissement et la sensation se règlent dans le processeur FFB, calibré pour une base Direct Drive de 12 N·m (poids 0,19). Les composantes de sous-virage, de survirage, de glissement longitudinal et de relief sont publiées avec les réglages `steering.cues` par défaut. Ces valeurs sont des estimations de simulation. [Calibration](../../../../docs/tire-model.md#modèle-defforts-à-brosses)
- ABS à cycles activé (`driverAids.abs.cycle`) : maintien 0,012 s, marches de réappui de 0,12 toutes les 0,010 s (÷ échelle du niveau), relâche arrêtée à 0,9 × cible, plancher de relâche de 0,05 au niveau 1 interpolé jusqu’à 0,65 au niveau 12, plancher relâché après 0,025 s sur place. Au niveau 8 (scénario headless « modulateur ABS à cycles ») : 17,7 cycles/s par roue avant, profondeur 0,41 ; 7,4 cycles/s (profondeur 0,53) au niveau 2 et 33,8 cycles/s (profondeur 0,36) au niveau 12 ; niveau 0 : aucun cycle. Ces valeurs sont des **hypothèses** (non mesurées sur la voiture) ; la distance de freinage 200 → 50 km/h change de +2,1 % sur sec et de −1,8 % sur mouillé. Impulsions de volant : `cues.absPulseNm` 3,5 N·m, `absPulseHertz` 40 Hz.

#### Retour de force et plats

- Plats de pneu au volant : le bloc `cues` n'existe plus. Un plat avant de 1,4 mm donne à la fréquence de roue (19 Hz à 150 km/h) environ 0,0036 N·m au volant de `VerticalNm` (le reste passe par `LongitudinalNm` et `LateralNm`). Mesure par `SteeringCue` (headless).
- Plat de pneu : aucun gain dans le manifeste (`cues.roadFlatSpotGain`, qui valait 56, n'existe plus). Le signal est physique : environ 0,002 N·m au volant par mm de plat à la fréquence de roue, par le déport au sol (12 mm, estimation) ; le niveau se règle par le curseur « Charge et route ».

#### Masse et répartition

- Véhicule vide : 1 170 kg, soit le poids BoP de 1 250 kg **qui inclut le pilote** (80 kg) moins ce pilote, sans essence. Composant `chassis` de 1 170 kg en (−0,2856 ; 0 ; 0,4419) m, inertie propre [418,9 ; 1 201,2 ; 1 294,5] kg·m² (estimations : position et inertie reprises de l’ancienne calibration à 1 400 kg, inertie mise à l’échelle de la masse ; calcul `artifacts/fuel-system/porsche_chassis.py`).
- Pilote : 80 kg en (−0,522 ; 0,287 ; 0,43) m, inertie [6 ; 6 ; 3] kg·m², déduit du repère `DriverEye` du modèle (œil + (−0,15 ; 0 ; −0,50) m, calcul `artifacts/fuel-system/porsche_driver.py`).
- Carburant : capacité de 86 kg, soit 117 L à 0,735 kg/L (approximation de simulation) ; demi-plein de 43 kg par défaut ; consommation spécifique de 270 g/kWh et débit au ralenti de 0,4 g/s (estimations) ; réserve à 8 L. Réservoir FT3 estimé à l’avant, devant le pilote, en (0,85 ; 0 ; 0,38) m, inertie [4 ; 3 ; 5] kg·m².
- Total par défaut : 1 293 kg (1 170 + 80 + 43), environ 42 % à l’avant (composant `chassis` avancé à X −0,22 m pour rendre la voiture sous-vireuse à la limite ; barres anti-roulis 24 000 / 8 000 N/m), centre de gravité vers 0,44 m et décalé de 1,7 cm vers la gauche (côté pilote).
- Le profil utilise le générateur moteur commun du jeu.

#### Recalage de la calibration

- Recalage de la calibration : frottement de pic `TarmacDry` 1,85 (longitudinal) / 2,20 (latéral) et masse BoP corrigée (le poids de 1 250 kg inclut le pilote), d’après une télémétrie MoTeC d’Assetto Corsa Competizione à Imola (accélération, freinage et vitesses de virage retrouvés ; moteur inchangé). Estimations de simulation : voir [la méthode](../../../../docs/vehicle-calibration.md#recalage-sur-télémétrie-motec-2026-11-24-et-2026-11-25).

- Porsche sèche : `peakSlipAngleLoadExponent` vaut 0,3 (sans unité), estimation, confiance faible : l’angle de saturation croît avec la charge en `(Fz/Fz0)^0,3`, la roue avant extérieure, plus chargée, sature donc plus tard que l’intérieure (le mouillé garde 0). `pneumaticTrail.decayExponent` vaut 3 (sans unité, estimation, confiance moyenne ; valeur précédente : 2) : le couple d’alignement du pneu avant culmine à 0,44 de l’angle du pic d’effort latéral (2,9° et 6,5°) et tombe à 32 % de son pic à cet angle, dans la bande d’un slick de course (pic à 0,38 à 0,55, 0,10 sous zéro à 0,40 du pic ; sources et lecture dans `docs/force-feedback.md`, « Allègement avant par la physique »). Essai avec l'exposant 0,3 seul : il faisait échouer trois scénarios, car la rampe s’arrêtait sur la première roue saturée (la roue intérieure, à 98,5 % avant l’extérieure)
  - elle s'arrête sur la saturation de l’axe avant. Conséquences mesurées : chasse pneumatique en virage lent 33 → 5 mm à la limite, couple de colonne physique à 98 % du pic d’effort à 89 % du maximum (le bras de levier mécanique, chasse 0,165 rad, porte près de 90 % du couple : la physique seule allège de 10 à 15 % au plus), couple physique du virage le plus lent d’Imola 51,7 → 56,2 N·m.

## Aérodynamique

La silhouette du GLB rasterisée à 1 mm donne **2,082 m²** après normalisation et correction de l’empattement. Les porte-à-faux AV/AR mesurent 1,079 / 1,164 m. La garde de carrosserie minimale est de 55 mm hors roues. Dans la région `X ≤ −1,64 m`, `Z ≥ 0,92 m`, les nœuds 100 et 106 donnent une envergure de 1,803 m et un centre géométrique `[−2,135, 0, 1,085] m`. Les sondes de carte de 70/103 mm AV/AR sont des références estimées à partir de la géométrie, avec une marge le long du fond vers l’arrière. [Commande de mesure reproductible](../../../../docs/aerodynamics.md#méthode-1--mesurer-dans-le-glb)

Le contact de la caisse avec le sol utilise 84 sondes `chassisGroundProbes` générées depuis le GLB par un script (`generate_chassis_probes.py`, absent du dépôt) (pas final 0,43 m dessous, 0,80 m dessus).

- Elles suivent le fond plat et le splitter (57 à 63 mm), les boucliers, les bas de caisse et le dessus de la caisse, hors boîtes des roues élargies de 40 mm.
- Les 12 sphères ne traitent plus que les obstacles.
- Elles suivent la carrosserie du GLB, hors volumes des roues (X de 0,91 à 1,59 m à l’avant, de −1,60 à −0,90 m à l’arrière, |Y| de 0,62 à 0,98 m).
- Le nez et les angles du bouclier avant atteignent X = 2,32 m avec un bas à 80 mm.
- Les angles arrière couvrent le bouclier jusqu’à X = −2,40 m et |Y| = 0,83 m, avec un bas à 140 mm au-dessus du diffuseur.
- Quatre sphères de flanc entre les roues atteignent la largeur de caisse (|Y| = 0,99 m) avec un bas à 180 mm, au niveau du bas de caisse latéral.
- Une sphère de fond plat centrée en `Y = 0` descend à 70 mm.
- Deux sphères de toit plafonnent à 1,19–1,20 m.
- Aucune sphère n’entre dans le volume des roues.

Porsche décrit un plancher surélevé à l’avant, un fond lisse, un diffuseur arrière et un aileron à attaches en col de cygne. La carte de jeu représente le splitter, le fond et l’aileron passif ensemble. Elle est synthétique. Le corps vaut `CD = 0,32`, `CL = 0`. La carte 5 × 5 ajoute `C_appui = 0,65–1,03`, `CD = 0,158–0,193` et 37,5–47 % de balance avant avant correction des écopes. Hors sol les coefficients du paquet valent 0,32 d’appui et 0,15 de traînée. Le décrochage de plancher commence à 43 mm et le rattachement prend une constante de 48 ms. Les réglages de roulis, de braquage, de lacet, de flexion et d’écopes sont des estimations consignées dans le manifeste. `rearDownforceScale` et `dragScale` règlent le paquet autour de la position de référence de l’aileron. [Porsche Motorsport](https://newsroom.porsche.com/en_AU/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29225.html) · [Manifeste et cellules de la carte](vehicle.json)

## Écran du tableau de bord et réglages du cockpit

L’écran `DISPLAY_243` (maillage 2 × 2 de 0,246 × 0,093 m, matériau `DISPLAY` aux UV de 1,125 à 1,885 en V) reçoit une image de 1024 × 390 px dessinée par le jeu (`dashboardDisplay` de `vehicle.json`, gabarit `gt3`). La disposition suit le manuel iRacing de la 911 GT3 R (992), section « Dash Pages » ; les LED d’éclairage (barre de régime, ABS, TC, PIT) restent celles du modèle, décrites plus bas.

| Zone | Contenu |
|---|---|
| Colonne gauche, RACE 1 | MAP, AC, THR, FC1, OIL TEMP, OIL PRESS, WATER TEMP, WATER PRESS, TC-LA, TC-LO, ABS |
| Colonne gauche, RACE 2 | Idem, avec FUEL USED, FUEL P. LAP, FUEL PRESS et FUEL LEVEL à la place des quatre valeurs du moteur |
| Colonne gauche, QUAL | Idem, avec le temps de la spéciale (LAPTIME : chrono en direct pendant la course, temps final à l’arrivée, dernier temps avant un nouveau départ) à la place des valeurs du moteur |
| Centre | Vitesse, rapport, boîte des pneus (pressions en kPa au centre, températures aux coins : bleu sous la plage de service, vert dedans, rouge au-dessus) |
| Colonne droite, RACE | LAP, LAPTIME (chrono en direct), TIME DIFF, PRED. TIME, BRAKE BIAS (écart à 50 %, barre 3 s après un changement) |
| Colonne droite, QUAL | TIME DIFF avec barre d’écart (centre = meilleur temps, ±1 s au bord), LAP, BRAKE BIAS |
| Surcouches | Limiteur de stand : écran vert (rouge au-dessus de la consigne), rapport, vitesse, consigne, régime en haut. Valeur modifiée : encadré bleu à droite. Carburant bas : encadré rouge à droite |

Écarts avec le manuel : les pressions d’huile, d’eau et de carburant ne sont pas simulées (tirets) ; AC et FC1, « inopérants » dans le manuel, valent 0 ; la spéciale n’a qu’un tour, donc LAP vaut 1, LAPTIME est le chrono en direct de la spéciale (le temps final à l’arrivée, la course précédente de la session avant un nouveau départ) et PRED. TIME est le meilleur temps plus l’écart courant ; les températures sont en °C et les pressions en kPa. Le moteur coupé n’a pas d’écran dédié. Les teintes, les polices et les dimensions sont une **hypothèse**. Le BRAKE BIAS affiche l’écart à 50 % comme le manuel : avec une part de couple de freinage de 62,2 %, la valeur par défaut est 12,22 (la part de couple n’est pas la pression de circuit des voitures réelles).

Réglages du cockpit (`physics.cockpit`) :

| Réglage | Plage | Effet dans le jeu | Confirmation |
|---|---|---|---|
| ABS | 0 (coupé) à 12, 8 par défaut | Échelle le glissement cible (0,12) de ×1,8 à ×0,6 et la vitesse de relâchement de ×0,5 à ×1,5 | Manuel : niveau 0 = coupé, niveau 8 = repère de départ, plus haut = plus d’intervention ; **hypothèse** : nombre de crans et échelles |
| Antipatinage (TC) | 0 (coupé) à 12, 6 par défaut | Même échelle sur le glissement cible (0,11) et la vitesse de coupure | Manuel : 0 = coupé, plus haut = coupure plus agressive ; TC-LA et TC-LO affichent la même valeur ; **hypothèse** : nombre de crans et échelles |
| Répartition de freinage | ±6 points, pas de 0,5, autour de 65,2 % avant (2 900 / 1 550 N·m) | Déplace le couple de freinage entre les essieux, total inchangé | Manuel : réglage en cockpit ; **hypothèse** : pas et plage |
| Cartographie de pédale (THR) | 0 (linéaire) à 10, 0 par défaut | Mélange la course de pédale à une courbe en S (`3t² − 2t³`) | Manuel : 0 = linéaire, plus haut = non linéaire « comme un papillon » ; **hypothèse** : nombre de niveaux |
| Cartographie moteur (MAP) | Une seule, fixe (1) | Aucun | Manuel : « non réglable » |

Les LED ABS et TC et les voyants du limiteur de stand continuent de suivre les signaux du solveur.

## LED du tableau de bord

Le boîtier de chronométrage Racelogic à droite de la planche de bord (`DISPALY_RACELOGIC_245`, quad de 0,080 × 0,026 m aux UV tournées d’un quart de tour) reçoit une image de 512 × 130 px, gabarit `lapTimer` (`lapTimerDisplay` de `vehicle.json`, `uvTransposed`) : chrono en direct de la spéciale en blanc et écart au meilleur temps, affichés en chiffres sept segments italiques comme l’écran LCD du vrai boîtier (segments éteints visibles en filigrane ; « PrEt » avant le départ, « FIn » à l’arrivée). Son voyant est `LED_RACELOGIC_325`, décrit plus bas.

Les LED sont des enfants de `Asset/COCKPIT_HR_185` autour de l’écran `DISPLAY_243` (colonne, z ≈ −0,575 : elles ne tournent pas avec le volant). Elles partagent le matériau `INT_LED` (texture grise de lentilles, sans pictogramme ni couleur, sans émission) : chaque LED reçoit un matériau dupliqué, et les couleurs sont celles de la configuration. Le détail est dans `dashboardLights` de `vehicle.json`.

| Nœud | Rôle retenu | Signal | Confirmation |
|---|---|---|---|
| `LEDRPM_0_261` … `LEDRPM_7_275` | 8 paires de shift lights, du bord (0) vers le centre (7) ; barres de 155 à 15 mm centrées | `rpm` relatif à `upshiftRpm`, clignote au point de passage et sur `revLimiter` | Géométrie (largeurs emboîtées) ; **hypothèse** pour les couleurs |
| `LED_1_285` (y ≈ 0,843) | rangée de gain du delta chrono | `lapDeltaSeconds` < 0 | **Hypothèse** : un maillage unique par rangée interdit une barre segmentée |
| `LED_6_287` (y ≈ 0,834) | rangée de perte du delta chrono | `lapDeltaSeconds` > 0 | **Hypothèse** |
| `LED_PIT_289` | limiteur de stand : clignote à 2 Hz, 6 Hz au-dessus de la consigne | `pitLimiter`, `pitSpeeding` | Nom du nœud ; réplique 991.2 GT3 R : « PIT LANE » |
| `LED_3_277` (x −0,52) | ABS, maintien 0,2 s | `absActive` | **Hypothèse** (Bosch Race ABS) |
| `LED_0_281` (x −0,486) | antipatinage, maintien 0,2 s | `tcActive` | **Hypothèse** |
| `LED_5_283` (x −0,125) | carburant bas | `lowFuel` | **Hypothèse** (réplique : LOW FUEL) |
| `LED_8_279` (x −0,091) | alarme : moteur (3 Hz) ou pression de pneu > 2,9 bar | `engineAlarm`, `tirePressureMaxBar` | **Hypothèse** |
| `LED_RACELOGIC_325` | enregistreur : orange clignotant en attente, vert fixe chrono en cours, éteint spéciale terminée | `stageState` | Nom du nœud ; matériau `LED_RACELOGIC` distinct |
| `LED_LIGHTS_208` | éclairage d’ambiance, allumé moteur en marche | `engineRunning` | **Hypothèse** : le rôle de phares n’est pas confirmé, le système de phares n’est donc pas ajouté |

Sources : écran Porsche de 10,3″ avec enregistreur intégré et Bosch Race ABS (documentation publique de la 992 GT3 R) ; réplique de la 991.2 GT3 R avec voyants régime, PIT LANE, ABS, TC et LOW FUEL. Ces sources restent maigres : les rôles marqués *hypothèse* sont à confirmer sur la voiture réelle. La texture `INT_LED` ne contient que des lentilles neutres ; les régions UV distinguent les LED (par exemple `LED_LIGHTS_208` couvre u 0,42–0,73, comme les voyants 0 et 5), pas leur fonction.

Le moteur donne 9 050 tr/min comme point de passage de chaque rapport (la poussée du rapport inférieur reste supérieure jusqu’au début de limitation). Systèmes ajoutés : `pitLimiter` 60 km/h, `fuel` (270 g/kWh, réserve 8 L), `engineThermal` (alarmes eau 112 °C, huile 145 °C).

## Direction et retour de force

Principe : voir « Principe : physique pure » dans [force-feedback.md](../../../../docs/force-feedback.md).

| Réglage | Valeur | Source ou estimation |
|---|---|---|
| Chasse, inclinaison de pivot, déport, Ackermann | issus de `physics.suspension.front.kinematics` | plus de réglage en pentes (refusés avec `kinematics`) : voir « Suspension et cinématique » |
| Inertie ramenée au volant (`system.inertiaKgM2`) | 0,02 kg·m² | estimation : deux roues, pneus et fusées de 0,6 à 0,7 kg·m² chacune autour du pivot ÷ 13² (rapport `steeringRatio`) ≈ 0,008, plus crémaillère et colonne ≈ 0,012 ; la jante de la base n'est pas comptée |
| Frottement de crémaillère (`system.frictionNm`) | 0,5 N·m au volant | estimation (crémaillère à assistance hydraulique de GT3, 0,3 à 0,8 N·m) |
| Amortissement (`system.dampingNmsPerRad`) | 0,7 N·m·s/rad | estimation (assistance et crémaillère) ; réglé pour que le volant lâché se stabilise à 150 et 243 km/h sans avance de phase |
| Butée (`system.rackStopRampRadians`, `rackStopDampingNmsPerRad`) | 0,06 rad, 2 N·m·s/rad | défauts (butée logicielle d'origine) |

## Suspension et cinématique

La voiture roule sur la cinématique de double triangle (`physics.suspension.front|rear.kinematics`, côté gauche, droit par symétrie ; repère géométrique du véhicule, X vers l'avant, Y vers la gauche, Z vers le haut). **Tout ce qui suit est une estimation** : aucune cote d'ancrage n'est publiée.

- **Type de train** : double triangle superposé aux deux essieux. Hypothèse non sourcée (aucune fiche publique du train de la GT3 R consultée) : la 992 de série a un train avant à double triangle et un arrière multibras ; ce dernier est approché par un double triangle équivalent (limite du modèle, voir le README physique). À confirmer.
- **Cotes publiques utilisées** : empattement 2,507 m, voies 1,627 m (avant) et 1,600 m (arrière) ; rayon de roue 0,3475 m ; centre de roue à Y 0,8135 m (avant) et 0,8 m (arrière).
- **Estimées** : triangle inférieur à 0,15 à 0,16 m du sol et triangle supérieur à 0,51 à 0,52 m (rotules de pivot) ; ancrages au châssis à Y 0,30 et 0,33 m ; biellette de direction à 0,17 à 0,19 m, course de crémaillère 8,7 mm/rad de volant (butée 49 mm) ; combiné et biellette de barre en position à peu près verticale, rapport de levier du ressort environ 0,67 à l'avant. Les ancrages sont posés pour retrouver l'ancienne géométrie : chasse 0,165 rad, inclinaison de pivot 0,14 rad, déport 12 mm, carrossage statique -0,04 rad à l'avant et -0,035 rad à l'arrière, pincement statique nul, Ackermann d'environ 0,42 (maintenant émergent).
- **Raideurs recalées** : raideur de ressort et de barre au combiné (rapport de levier appliqué), choisies pour garder à la roue les valeurs d'avant le plan : ressort avant 83 kN/m, arrière 103 kN/m, barres 24 / 8 kN/m, amortisseur 6,5 kN·s/m. Combiné ressort 184,9 / 222,8 kN/m, amortisseur 14,5 / 14,1 kN·s/m, barre 33,9 / 11,3 kN/m. Le scénario « cinématique des véhicules » affiche les écarts à la voiture à roue coulissante (période de caisse, roulis, plongée, couple au volant, angles de braquage) et les borne.
- Essais restants sur le Moza R12 V2 : vibreurs, freinage en courbe, compressions, transitions.

## Masses non suspendues et pneus

Masse et répartition statique à l’avant : 1 293 kg / 42 % (1 170 kg à vide + pilote 80 kg + demi-plein 43 kg). Masse non suspendue par roue AV / AR : 37 / 40 kg. Raideur radiale par pneu AV / AR : 275 / 285 kN/m. Amortissement radial par pneu AV / AR : 1 300 / 1 400 N·s/m. Ces valeurs combinent des données de référence et des estimations pour les composants, les pneus, la suspension et les collisions.

Composés (`physics.tires.compounds`) : `slick` (valeurs ci-dessus) et `wet` (pneu pluie). **Estimations de simulation**, sans donnée du manufacturier, confiance faible : adhérence sèche × 0,80 ; μ latéral et longitudinal mouillés × 1,4 ; fenêtre 40–75 °C, `hotGripLoss` 0,45, `wearRate` 0,006, capacité thermique 6 500 J/°C ; sculptures 3 mm, évacuation 1,5 mm.

### Plats de pneu (valeurs estimées)

`flatSpotDepthMmPerMJ` = 4,5 mm/MJ et `flatSpotMaxDepthMm` = 3 mm, identiques à l'avant et à l'arrière. Ce sont des estimations de comportement, sans donnée de manufacturier, réglées sur trois cibles : un blocage franc de 0,5 s à 180 km/h laisse un plat de 0,2 à 0,5 mm (mesuré 0,336 mm), un blocage de 1,5 s un plat d'au moins 1 mm (mesuré 1,147 mm), et l'ABS au niveau par défaut ne laisse aucun plat au-delà de 0,05 mm sur un tour d'Imola de l'IA (mesuré 0,012 mm). Coût du calcul du plat à 4 000 Hz : environ 5 % du temps de pas. Scénarios : `valeurs livrées de la Porsche` (blocage de 0,5 s et de 1,5 s), `plats de pneu : coût par pas` et `IA : tour d'Imola piloté par le module d'IA` (relevé du plat maximal).

### Carcasse et carrossage (valeurs estimées)

Les slicks utilisent des facteurs hors piste estimés par essieu : herbe 0,85, terre 0,90, gravier, sable et vibreur 1,00 ; ils restent à calibrer.

Aucune donnée de manufacturier : valeurs d'estimation pour une GT3 sur slicks, à affiner par télémétrie.

| Paramètre | Avant | Arrière | Remarque |
| --- | --- | --- | --- |
| Carrossage statique | `steering.front.camberRadians` −0,04 rad (−2,3°) | `staticCamberRadians` −0,035 rad (−2,0°) | négatif = haut vers l'intérieur ; plage GT3 usuelle −3 à −4° / −1,5 à −2,5° : l'avant est volontairement plus faible, −0,06 rad avec −0,6 rad/m fait échouer la cohérence 400 / 4 000 Hz du blocage et l'A/B Mz(α) |
| Pente de débattement | `camberGainRadiansPerMeter` −0,3 rad/m (−0,17°/cm) | — (non modélisée à l'arrière) | plus de carrossage négatif en compression |
| Poussée de carrossage | `camberThrustPerRad` 0,3 | 0,3 | rad⁻¹ ; 2 (valeur « typique » du schéma) fait passer le couple à 98 % du pic latéral de 88 % à 98 % et le délai de Mz de 12,5 à 190 ms : trop fort pour un pneu de course |
| Optimum de μ | `camberGripOptimumRadians` 0,05 rad | 0,05 rad | — |
| Courbure de μ | `camberGripLossPerRad2` 5 rad⁻² | 5 rad⁻² | gain de μ d'environ 1 % ; 20 portait l'allègement à 96 % |
| Déport de charge | `camberLoadShiftPerRad` 4 rad⁻¹ | 4 rad⁻¹ | chauffe et usure seulement |
| Relaxation longitudinale | `longitudinalRelaxationLengthMeters` 0,05 m | 0,05 m | 0,10 m fait échouer le roulage d'Imola (« chemins, vibreurs, stands et tour ») et 0,15 m empêche le départ arrêté du scénario du volant lâché |
| Carcasse latérale ressort-amortisseur | `carcassLateralDampingRatio` 0 (filtre du 1er ordre, 0,27 m) | 0 | **non activée** : à ζ = 1, le pas de volant monte de 12,5 à 25 ms, mais la continuité du braquage de l'IA à Imola (1,46 % des pas à la limite pour 0,5 % admis) et le plafond FFB d'Imola échouent ; à ζ = 0,7 le rappel au décrochage tombe de 20,5 à 11 N·m |

### Déformation visuelle des pneus

`visual.tireDeformation` utilise les valeurs par défaut du manifeste : gains radial, latéral et longitudinal à 1,0, `bulgeFactor` 0,6, `influenceAngleDegrees` 70°, `maxDeflectionFraction` 0,45, `smoothingSeconds` 0,015 s. Seul `tireMeshes` est renseigné (`GEO_TIRE_LF_12`, `GEO_TIRE_RF_45`, `GEO_TIRE_LR_23`, `GEO_TIRE_RR_34`, relatifs au groupe de roue). Géométrie mesurée sur le maillage du pneu : rayon extérieur R = 0,3535 m, rayon de jante Rb = 0,2489 m, largeur 2W = 0,3579 m. Valeurs mesurées en headless : déport latéral AVD en virage à gauche à 25 m/s +3,6 mm ; pic radial AVG sur un vibreur de 30 mm à 150 km/h 15,4 mm contre 11,3 mm en statique ; raideur latérale de carcasse effective `k_y` ≈ 618 kN/m. L’effet est discret aux gains par défaut ; `lateralGain` 2 à 3 l’accentue (essai en jeu à faire).

## Ralenti

`engine.idleCombustionFluctuation` : 3 événements par tour, amplitude périodique 0,12, variabilité de cycle 0,035. Ce sont des estimations, faute de mesures sur la voiture réelle : à affiner par télémétrie (régime instantané et couple au ralenti moteur chaud, transmission découplée).

## Audio

Banque : la voiture utilise `audio/lm_911_992_gt3r.bank` (149 Mo). Sans `bank`, ou si la banque ne se charge pas, la voiture n'a pas de son moteur (vibrations seules). Les boucles `engineExt`/`engineInt` de cette banque sont muettes au-delà de 9 000 tr/min (mesuré avec `tools/fmod_bank_inspect`, pied à fond : niveau normal à 9 000, nul dès 9 010), alors que la voiture coupe à 9 250 : `audio.studioParameters.engineRpmScale` 0,97297 (9 000 / 9 250) envoie 9 000 tr/min au rupteur et 8 732 à la reprise, ce qui garde le rebond du limiteur audible et supprime le trou au passage des rapports (9 050). Hauteur du son environ 3 % plus grave. Scénario : `StudioAudioScenarios.PorscheLimiterWithinBankSamples`. Détails des rôles, paramètres et événements non branchés : [architecture audio](../../../RacingGame.Audio/README.md#fmod-studio-et-manifeste-véhicule).

Crissement : bloc `squeal` de chaque composé, slick 1,15 à 2,5 de saturation, pluie 0,9 à 2,0 (estimations à régler à l'écoute). Modèle et mesure en virage : [Crissement des pneus](../../../RacingGame.Audio/README.md#crissement-des-pneus).

Valeurs de la Porsche 992 GT3 R, réglées pour le son d'un vibreur de circuit (claquement, martèlement et bourdonnement rapides et rythmés d'un pneu et d'une suspension raide qui frappent des arêtes surélevées) et à affiner à l'oreille. Mesure sur le vibreur rapide d'Imola (force de la roue avant gauche) : à 22 m/s, 88 % de l'énergie se trouve sous 40 Hz (mouvement de caisse, la « pulsation » lente)

- à 45 m/s la cadence des arêtes monte vers 40–80 Hz et les chocs ajoutent 10–20 % au-dessus de 80 Hz. `highPassHz` 70 retire donc ce mouvement de caisse, qui rendait le son ronflant et écrasé (facteur de crête 1,7), et ne garde que les chocs
- trois résonances le colorent : 85 Hz (le « thud » du plancher), 150 Hz (le claquement des panneaux) et 230 Hz (le bourdonnement de la cage), puis passe-bas à 380 Hz. Avec ce réglage, la part de 120–250 Hz passe de 3 % à 45 % et le facteur de crête de 1,7 à 3,0 au premier vibreur d'Imola (22 m/s) : les chocs ressortent au lieu de se fondre. Au-dessus de 200 Hz (physique à 400 Hz), la source ne contient rien : le bourdonnement demande une fréquence de simulation de 800 Hz ou plus. `exteriorGain` 3 compense l'atténuation de distance de la caméra poursuite (~1/3 à 6 m). `gainPerNewton` 4,5e-4 et `limiterCeiling` 0,9 (le plafond doit rester sous 1 : la sortie est bornée à ±1, au-delà elle écrête)
- avec `studioCabinVibrationGain` 6, le vibreur d'Imola atteint le plafond du limiteur dès 22 m/s et le sature sur les chocs à 45 m/s.

## Calibrage réel (sec)

Bandes D1 à D10, P1, P2 de `docs/calibration-references.md`, mesurées par `--calibrate-real 2024_porsche_992_gt3_r --group dry` (P1 : `--group qss`). Départ : D6 0,194 °/g et D8 0,097 s hors bande ; les autres sont dans leur bande.

| Levier | Avant → après | Bandes touchées | Mesure avant → après |
|---|---|---|---|
| `rearModel.nominalLoadNewtons` (équilibre) | 3770 → 4000 N : le pneu arrière sature plus tard, un peu plus de sous-virage | D6, D7, D5 | D6 0,194 → 0,219 ; D7 0,283 → 0,332 ; D5 89,4 → 89,1 m |
| `massComponents[chassis].inertiaKgM2` z (transitoire) | 1294,5 → 1500 kg·m², masse totale inchangée | D8, D9, D10 | D8 0,097 → 0,106 s ; D9 1,41 → 1,32 % ; D10 0,074 → 0,072 s |

Bande bloquante : D6 reste à 0,219 °/g (min 0,3). Essais annulés ou refusés : `antiRollRateNPerMeter` avant 33900 → 50000 (D6 0,193) et 90000 avant / 2000 arrière (D6 0,254)

- `peakSlipAngleDegrees` slick avant 10 ou 11° (D6 0,253 / 0,272) et 9° (D6 0,341 avec arrière 4500 N) : casse le scénario « composé de pneu par essieu » (profil sec codé à 8°)
- `lateralRelaxationLengthMeters` slick avant 0,27 → 0,33 (D8 0,095, mauvais sens)
- `frontModel.nominalLoadNewtons` 2500 à 2900 N (D6 0,27 à 0,35) : « pneus pluie » échoue (sortie du cercle à 92–103 s)
- `rearModel.nominalLoadNewtons` 4300 à 5000 N (D6 0,33 à 0,37) : « gomme : adhérence en virage établi » sort de sa borne (gomme sèche 101,5 à 101,8 % pour 102 % minimum) et la référence de « frontière : équivalence pneus » change
- à 5000 N D8 0,098 s et « pneus pluie » échoue (bande à 44 °C). D6 ≥ 0,3 n'est atteint qu'en sortant d'un autre scénario : non forcé, à trancher plus tard.

QSS Imola sec, slick : 101 s (P1 [99 ; 103] OK). P2 269 km/h. Bandes mouillées (W) : voir ci-dessous.

## Calibrage réel (mouillé)

Bandes W1 à W16, mesurées par `--calibrate-real 2024_porsche_992_gt3_r --group wet` (W12, W13 : `--group qss`). Départ (H0 0,15 mm) : W4, W6 lat hors (est.), W8 à W10 et W16 hors bande, W12, W13 hors (est.).

| Levier | Avant → après | Bandes touchées | Mesure avant → après |
|---|---|---|---|
| `WetnessReferenceMeters` (code, commits séparés) | 0,15 → 0,28 mm | W16, W1, W3 à W7 | W16 0,975 → 0,91 ; W1 lat slick 0,78 → 0,87 avec les multiplicateurs ci-dessous |
| slick `tarmacWet` multiplicateurs long / lat | 0,378 / 0,309 → 0,30 / 0,31 | W1, W3, W5, W11 | W1 0,78 / 0,73 → 0,87 / 0,80 ; W3 0,42 / 0,43 → 0,54 / 0,44 ; W5 0,38 / 0,40 → 0,41 / 0,33 |
| pluie `tarmacWet` multiplicateur lat | 0,541 → 0,56 (long 0,662 inchangé) | W2, W4, W6, W7, W16 | W4 lat 0,55 → 0,61 ; W6 lat 0,54 → 0,56 ; W7 lat 0,54 → 0,55 ; rapport pluie / slick mouillé latéral 1,445 (« pneus pluie » : 1,4 ± 0,05, d'où le 0,31) |
| pluie `evacuationMm` | 1,5 → 0,4 | W8, W9, W10, W7 frein | W8 1,15 → 0,91 ; W9 1,16 → 0,32 ; W10 0,33 → 0,38 ; W7 frein 0,55 → 0,49 |

Bandes bloquantes encore hors : W9 0,326 (bande [0,7 ; 0,9]) et W10 0,378 (bande [0,4 ; 0,75]). Le décrochage d'aquaplanage (`Aquaplaning.cs`, constantes de code) ne dépend que de la hauteur utile h − `evacuationMm` : il est nul ou saturé en moins de 0,3 mm d'écart, donc W8 (0,5 mm), W9 (1 mm) et W10 (2,5 mm) ne peuvent pas être gradués ensemble par ce seul levier. Essais : `evacuationMm` 0,1 / 0,2 / 0,3 / 0,6 / 0,9 / 1,2 / 1,5 (W8 0,31 / 0,31 / 0,59 / 1,09 / 1,09 / 1,09 / 1,09 ; W9 0,32 / 0,32 / 0,33 / 0,32 / 0,96 / 1,15 / 1,15 ; W10 0,41 / 0,40 / 0,38 / 0,35 / 0,34 / 0,33 / 0,33) : W10 n'est dans sa bande qu'à 0,1 mm, où W8 s'effondre

- 0,4 mm garde W8 et laisse W9 et W10 à décider. `slidingVelocityScaleMps` 1 et 12 : W10 0,383 et 0,39 (sans effet). `loadSensitivity` pluie 0 → 0,15 : W8 inchangé, annulé.

Effet de bord : W12 0,252 → 0,374 et W13 0,502 → 0,732 (hors bande, estimées, validation sans réglage). QSS Imola sec 101 s, P1 OK.

## Sources des valeurs

Recherche web du 2026-12-01. Seules les valeurs ci-dessous ont été trouvées ; le reste des cibles du véhicule (`targets/2024_porsche_992_gt3_r.json`) reste `estimate`. Rapports, pont, régime maxi, voies, répartition des masses, freins, appui, traînée, 0-100, pointe, télémétrie Imola, pneu slick et effort de direction : introuvables dans des sources publiées, donc non renseignés.

| Grandeur | Réel (source) | Manifeste |
|---|---|---|
| Masse BoP | environ 1 250 kg, pilote compris (Porsche ; stuttcars.com) | voir ci-dessus, non modifié |
| Puissance | jusqu'à 416 kW / 565 ch selon BoP (Porsche ; stuttcars.com) | non modifié |
| Cylindrée | 4 194 cm³ (stuttcars.com) | non modifié |
| Empattement | 2 507 mm (Porsche ; stuttcars.com) | non modifié |
| Réservoir | environ 117 L, cellule FT3 (stuttcars.com) | non modifié |
| Pneus de transport | 30/68-18 avant, 31/71-18 arrière ; jantes 12,5 J x 18 avant (stuttcars.com) | non modifié |
| Pole LMGT3, Imola 2024 | 1:42.365, Manthey PureRxcing, Hyperpole (Wikipedia, FIA) | P1 |
| Longueur d'Imola | 4,909 km (site officiel de l'autodrome via visitareimola.it ; formula1.com) ; dénivelé : 30 m non officiel, non retenu | circuit |

Sources consultées :

- Fiche de lancement, Porsche Motorsport, 2022, https://newsroom.porsche.com/en/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29201.html (cité par la recherche, non rouvert).
- Porsche 911 GT3 R (992.1) 2023-2025, Specifications and Performance, stuttcars.com, https://www.stuttcars.com/porsche-911-gt3-r-992-1-2023-2025-specifications-performance/ (consultée le 2026-12-01).
- 2024 6 Hours of Imola, Wikipedia, https://en.wikipedia.org/wiki/2024_6_Hours_of_Imola (consultée le 2026-12-01).
- WEC : Fuoco claims Imola pole, FIA, 2024, https://www.fia.com/news/wec-fuoco-claims-imola-pole-leading-ferrari-1-2-3-home-soil (cité par la recherche, non rouvert).
- Autodromo Enzo e Dino Ferrari, https://visitareimola.it/eng/autodromo-enzo-e-dino-ferrari (cité par la recherche).

## Ligne droite

Mesures `--calibrate 2024_porsche_992_gt3_r`, bandes E1 à E6 de `targets/2024_porsche_992_gt3_r.json` (toutes `estimate` sauf E6). Départ : masse 1293 kg (E6 max 1288), 0-100 4,04 s (E1 max 3,9) ; E2, E3, E4, E5 dans leur bande.

| Levier | Avant → après | Cible : mesure avant → après | Source ou calcul |
|---|---|---|---|
| `massComponents[chassis].massKg` | 1170 → 1160 kg (total roulant 1293 → 1283 kg) | E6 1293 → 1283 kg ; E1 4,04 → 4,01 s | Fiche Porsche et stuttcars.com : environ 1250 kg BoP, pilote compris, soit 1170 kg à vide ; la fiche dit « environ », bande ±3 % : 1240 kg pilote compris (-0,8 %) reste dans l'incertitude, demi-plein de 43 kg conservé par convention |
| `gearbox.efficiency` | 0,94 → 0,96 | E1 4,01 → 3,96 s ; E3 6,11 → 5,98 s | estimation : boîte à crabots séquentielle et pont, 0,95 à 0,97 usuel en course |
| `gearbox.finalDriveRatio` | 3,85 → 4,00 | E1 3,96 → 3,89 s ; pointe 269 → 260 km/h (au rupteur en 6e) | rapport de pont non publié : estimation, plage de choix d'un pont de course (±5 %) |
| `gearbox.forwardRatios[5]` (6e) | 1,080 → 1,030 | pointe 260 → 272 km/h (limitée par la puissance, plus par le rupteur) | rapport non publié : estimation ; étagement 1,41 / 1,27 / 1,23 / 1,18 / 1,19 |

Résultat : 0-100 3,89 s, 0-200 9,86 s, 100-200 5,97 s, pointe 271,6 km/h, SCx de roue libre 1,04 m² (environ 0,15 g à 200 km/h), masse 1283 kg. Moteur, traînée et pneu non modifiés (moteur : 416 kW à 8 750 tr/min conforme à la BoP). Quatre mesures de la ligne droite ; budget de 12 respecté.

## Pneu sec

Mesures `--limit 2024_porsche_992_gt3_r` (L1 à L7, bandes `estimate` guidant le réglage par exception) puis `--calibrate`. Départ : L2 0,845 (bande 0,88-0,98) et L6 0,150 (0,07-0,14), les autres mesures du pneu dans leur bande ; D1 1,68 g et D2 1,80 g dans leur bande, aucun réglage de grip ni d'appui nécessaire. La fiche `tools/tire_sheets/porsche_992_gt3r_dry.json` est alignée sur le manifeste (exposant de charge de la dérive au pic 0,3, exposant de chasse 3,0 : aucun changement de comportement) et le fragment du composé est contrôlé par `tire_sheet.py --check`.

| Levier | Avant → après | Cible : mesure avant → après | Source ou calcul |
|---|---|---|---|
| `compound.front.lateralSlidingGripFraction` (étape 3) | 0,72 → 0,80 | L2 0,845 → 0,889 (av et ar) ; L10 140 → 134° | estimation : un slick GT garde 85 à 95 % de son effort latéral au double de la dérive du pic (Pacejka, Tire and Vehicle Dynamics, chap. 3) |
| `compound.front.tractionSlip.peakSlipRatio` (étape 3) | 0,15 → 0,13 | L6 0,150 → 0,130 ; L7 0,887 → 0,897 ; E1 3,89 → 3,82 s | estimation : le pic longitudinal d'un slick de course se situe à 8-13 % de glissement ; 0,12 portait L9 à 0,944 comme 0,13 à 0,932 (voir journal) |

Résultat : L1-L7 dans leur bande aux deux essieux (L2 0,889 en bord de bande), D1 1,67 g, D2 1,79 g, E1-E5 tenues (0-100 3,82 s, pointe 272 km/h), P1 100,7 s. Cinq mesures `--limit` ; budget de 12 respecté. Validation headless : 0 `FAIL`, 4 `ECARTS` (deux nouveaux : littéral du profil sec et écrêtage FFB 11,14 N·m, notés au journal). `SolverRevision` 3 → 4 (empreintes régénérées, solveur inchangé). Le freinage (`brakeSlip` 0,16), le grip et la sensibilité à la charge ne sont pas modifiés.

## Limites connues

Cibles de `src/RacingGame.Physics.Headless/targets/2024_porsche_992_gt3_r.json` (plan 31, `docs/calibration-references.md`) : 59 cibles, 11 bloquantes (7 `sourced`, 4 `validated` : L1, L5, L6, L11), 48 restées `estimate` (D1-D10, P2, W1-W7, W12-W14, W16, E1-E5, T1-T10, F1-F3, L2-L4, L7-L10, L12), bandes non confirmées par une source de course.

- L10 (angle de volant à 2·α_pic, [10-60] °) : 134 °, hors bande, cible contestée : 2·α_pic moins la dérive à 0,95·a_y max fait environ 11 ° de dérive d'essieu, soit plus de 100 ° de volant à 13:1 ; aucune source de course ne corrige la bande.
- L9 (couple à a_y max / couple maximal) : 0,932 contre [0,40-0,90] : le bras de levier mécanique porte l'essentiel du couple de colonne, aucune valeur de la plage réelle (chasse de pivot 5 à 9,5 °, `decayExponent`, `slidingTrailFraction`) ne l'amène dans la bande. Même cause que le volant qui s'allège peu avant la glisse avant (essai en jeu du 2026-12-02).
- F1 (couple de colonne à 1 g, R 80 m) : 37,8 N·m contre [5-25] : aucune assistance de direction dans le manifeste ni le solveur.
- Perte de l'arrière peu perçue (essai en jeu) : L2, L7 et L12 sont dans leur bande, aucune mesure ne couvre la transmission de la perte de l'arrière au couple de colonne ; rien retouché.
- Chasse de pivot, rapport de pont et 6e : estimations (pont et rapports non publiés).
- Tour lancé du pilote à Imola : 2:27,565, soit 46,5 % au-dessus du QSS (P1 100,7 s dans la bande) ; écart du pilote (pneus froids, survirage au freinage), pas de la voiture.
- T10 (vitesse mini Variante Bassa) : non mesurable, le profil n'y a pas de minimum de vitesse. A1-A4 (ABS, antipatinage) : pas de cible, aucune source.
- Essais matériels restants (base Moza R12 V2) : vibration à l'arrêt, niveau du couple à 1 g, cadence de 360 Hz, résolution du codeur ; essais en jeu à refaire après le plan.

## Attribution du modèle

[2024 Porsche 992 GT3 R](https://sketchfab.com/3d-models/2024-porsche-992-gt3-r-b76c9b2ae2d548c3869426eac4ab8a19) par [Dave Love](https://sketchfab.com/Tyler_Dave), sous licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Adaptations pour RacingGame décrites ci-dessus.
