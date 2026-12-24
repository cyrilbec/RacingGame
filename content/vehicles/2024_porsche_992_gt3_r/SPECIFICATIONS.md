# Porsche 911 GT3 R (992) 2024

## Références constructeur

La fiche de lancement de la génération 992 indique une masse d’environ 1 250 kg selon la Balance of Performance (voiture vide, sans pilote ni essence), une longueur de 4,619 m, des largeurs hors tout de 2,039 m à l’avant et 2,050 m à l’arrière, et un empattement de 2,507 m. Le six-cylindres à plat atmosphérique de 4,194 L entraîne les roues arrière par une boîte séquentielle à six rapports avec différentiel autobloquant. Le régime maximal est de 9 250 tr/min et la puissance annoncée est d’environ 416 kW. [Fiche Porsche Motorsport](https://newsroom.porsche.com/en/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29201.html)

## Modèle et réglages RacingGame

#### Modèle et GLB

- Le GLB a été réorienté vers `-Z` et remis à l’échelle. Ses textures sont intégrées. Après normalisation à 4,619 m de long, il mesure environ 1,985 m de large et 1,214 m de haut. Les voies de 1,627 m à l’avant et 1,600 m à l’arrière viennent des moyeux du GLB. L’empattement visuel de 2,438 m est ajusté à la valeur constructeur par la vue commune.
- Les deux rétroviseurs de portière du GLB (`MIRROR_L`, `MIRROR_R`, dont les noms sont inversés par rapport au repère : le conducteur est à gauche, X < 0) sont de vrais miroirs en vue intérieure (un `SubViewport` de 320 px de haut chacun, œil réfléchi par le plan de la face). Le rétroviseur central (`MIRROR_C_327`) est lui aussi un vrai reflet (`visual.centerMirrorMode: "mirror"`, orientation du maillage conservée, pas de réglage) : il montre l’habitacle arrière et l’arceau (la lunette arrière est obstruée dans le modèle, la piste n’y apparaît pas) ; `"camera"` le remplacerait par un écran de caméra arrière. Les trois sont sur la couche visuelle 2. Hors vue intérieure, le matériau d’origine est conservé. « Regarder derrière » place la caméra juste derrière l’aileron, à hauteur de toit.
- Le harnais (`CINTURE_ON_106`, un seul maillage) est animé par shader : sangles d’épaule suivant le buste, ceinture ventrale fixe ; amplitudes et raideurs sont des **hypothèses**.
- Le filet de vitre (`porsche_992_gt3_r_net_107`) est animé par shader : bords fixes, centre qui fléchit de quelques millimètres (filet tendu) selon les accélérations, avec une ondulation sur les chocs ; fréquences, amortissement et débattements sont des **hypothèses** (non mesurées).
- La lunette arrière est rendue transparente dans le GLB : ses triangles (`INT_Windows_225`, vitrage extérieur `porsche_992_gt3_r_exterior_SUB6_56`, bandeau noir de `EXT_Banner`) forment une primitive à part, au matériau `REAR_GLASS_CLEAR` (alpha 0,04). Elle masquait la vue du rétroviseur central. Un GLB réexporté depuis la source doit refaire cette coupe.
- Une peluche capybara (`props/capybara_plush.glb`, environ 6,6 × 3,6 cm, pelage en poils bruns roux) est suspendue par un fil court (longueur 9 cm jusqu’au centre de la peluche) sous le rétroviseur central (`MIRROR_C_327`, `visual.nodes.centerMirror`). Elle est purement visuelle et se désactive avec `visual.keychain.enabled: false` dans `vehicle.json`.

#### Essuie-glace central

- L’essuie-glace central (`WIPER_329`, balai et bras) est commandé par un moteur (`visual.wipers` de `vehicle.json`, marqueurs `WiperPivot` et `WiperMotor` de `model.tscn` ; pivot au bas du pare-brise, z ≈ −1,14 dans le GLB, vitre inclinée d’environ 28°) : balai unique de 0,89 m (rayon effectif 0,57 m), garé au centre : `restAngleDeg` 80, `sweepAngleDeg` −160, `phaseDeg` 90, soit un balayage de −80° à +80° (loi de la tringlerie : [Tringlerie](../README.md#tringlerie)). Le caoutchouc ne reste dans l’enveloppe du pare-brise que jusqu’à 31,5° à gauche et 27,5° à droite d’après la géométrie du GLB : au-delà, le balai sort de la vitre (choix de rendu assumé).
- Modes `Off`, `Intermittent`, `Low`, `High`, « un balayage ». À l’arrêt (`Off`) il reste passif : il se soulève sous la portance (≈ 9° à 300 km/h), dévie en dérapage ou en virage et vibre à haute vitesse. **Hypothèses** (non mesurées sur la voiture réelle) : 45 cycles/min en `Low`, 65 en `High`, pause intermittente de 4 s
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
- Les pneus utilisent le modèle à brosses. Sur sec, la saturation est à 8° de dérive, κ* vaut 0,16 au freinage et 0,13 en motricité, et la chasse pneumatique est de 34 mm. Sur mouillé, la saturation est à 6° et la relaxation de carcasse reste à 0,27 m. Le couple de direction est un couple d’alignement pur (38 N·m au pic en virage rapide, 41 N·m au tour d’Imola) : le poids, l’amortissement et la sensation se règlent dans le processeur FFB, calibré pour une base Direct Drive de 12 N·m (poids 0,19). Les composantes de sous-virage, de survirage, de glissement longitudinal et de relief viennent de la physique seule (le manifeste n'a pas de bloc `steering.cues`). Ces valeurs sont des estimations de simulation. [Calibration](../../../docs/tire-model.md#modèle-defforts-à-brosses)
- ABS à cycles activé (`driverAids.abs.cycle`) : maintien 0,012 s, marches de réappui de 0,12 toutes les 0,010 s (÷ échelle du niveau), relâche arrêtée à 0,9 × cible, plancher de relâche de 0,05 au niveau 1 interpolé jusqu’à 0,65 au niveau 12, plancher relâché après 0,025 s sur place. Au niveau 8 (scénario headless « modulateur ABS à cycles ») : 17,7 cycles/s par roue avant, profondeur 0,41 ; 7,4 cycles/s (profondeur 0,53) au niveau 2 et 33,8 cycles/s (profondeur 0,36) au niveau 12 ; niveau 0 : aucun cycle. Ces valeurs sont des **hypothèses** (non mesurées sur la voiture) ; la distance de freinage 200 → 50 km/h change de +2,1 % sur sec et de −1,8 % sur mouillé.
#### Retour de force et plats

- Plats de pneu au volant : le signal est physique, sans gain dans le manifeste (pas de bloc `cues`). Un plat avant de 1,4 mm donne à la fréquence de roue (19 Hz à 150 km/h) environ 0,0036 N·m au volant de `VerticalNm` (le reste passe par `LongitudinalNm` et `LateralNm`), soit environ 0,002 N·m par mm de plat, par le déport au sol (12 mm, estimation) ; mesure par `SteeringCue` (headless). Le niveau se règle par le curseur « Charge et route ».

#### Masse et répartition

- Véhicule vide : composant `chassis` de 1 250 kg en (−0,22 ; 0 ; 0,4419) m, inertie propre [451,4 ; 1 294,4 ; 1 616,4] kg·m². C’est la masse d’homologation, **sans pilote ni essence ni lest** ([FIA, annexe J, art. 257A, 201](https://www.fia.com/sites/default/files/257a_2024.pdf) ; [tableau de BoP SRO du 26/04/2025](https://www.gt-world-challenge-america.com/documents/notice/1438/f8ff82bd4e7af413592def5ffa0eb6.pdf) : 1 250 kg, plus 65 kg de BoP). Le lest de BoP, propre à chaque épreuve, n’est pas compté. Position et inertie : estimations (inertie proportionnelle à la masse).
- Pilote : 80 kg en (−0,522 ; 0,287 ; 0,43) m, inertie [6 ; 6 ; 3] kg·m², déduit du repère `DriverEye` du modèle (œil + (−0,15 ; 0 ; −0,50) m).
- Carburant : capacité de 86 kg, soit 117 L à 0,735 kg/L (approximation de simulation) ; demi-plein de 43 kg par défaut ; consommation spécifique de 270 g/kWh et débit au ralenti de 0,4 g/s (estimations) ; réserve à 8 L. Réservoir FT3 estimé à l’avant, devant le pilote, en (0,85 ; 0 ; 0,38) m, inertie [4 ; 3 ; 5] kg·m².
- Total par défaut : 1 373 kg (1 250 + 80 + 43), environ 42 % à l’avant (composant `chassis` avancé à X −0,22 m pour rendre la voiture sous-vireuse à la limite ; barres anti-roulis 24 000 / 8 000 N/m à la roue), centre de gravité vers 0,44 m et décalé de 1,8 cm vers la gauche (côté pilote).
- Le profil utilise le générateur moteur commun du jeu.

#### Recalage de la calibration

- Frottement de pic `TarmacDry` 1,85 (longitudinal) / 1,92 à l’avant et 2,02 à l’arrière (latéral), pneu pluie 1,48 / 1,60 : estimations de simulation. Le latéral est réglé sur le tour théorique de Sebring (117,8 s, contre 118,0 s pour l’AMG et 122,2 s pour la Cup), dans l’ordre des qualifications IMSA 2025 (Porsche 1:59,397, Mercedes 1:59,684). Les 5 % de plus à l’arrière, comme sur la Cup, tiennent l’arrière au lever de pied à 95 % de la limite, pneus arrière à 100 °C (dérapage 2,7°, contre 23° à adhérence égale).
- Historique (clé retirée au plan 123, refusée par le chargeur, sans effet aujourd'hui) : `peakSlipAngleLoadExponent` 0,3 (sans unité, estimation, confiance faible) : l’angle de saturation croît avec la charge en `(Fz/Fz0)^0,3`, la roue avant extérieure, plus chargée, sature donc plus tard que l’intérieure (le mouillé garde 0). exposant de décroissance de la chasse (retiré au plan 123) 2 (avant 3 ; calé sur la bande de référence, provisoire, plan 119 : `R98` 87,7 %, `MzRatio` 0,458 au rapport « texture FFB » à 1 000 Hz, jamais sourcé ; un Mz calculé depuis l'état de la brosse le remplacera) : avec 3, le couple d’alignement du pneu avant culminait à 0,44 de l’angle du pic d’effort latéral (2,9° et 6,5°) et tombe à 32 % de son pic à cet angle, dans la bande d’un slick de course (pic à 0,38 à 0,55, 0,10 sous zéro à 0,40 du pic ; sources et lecture dans `docs/force-feedback.md`, « Allègement avant par la physique »).
- La rampe de saturation s’arrête sur la saturation de l’axe avant, et non sur la première roue saturée (l’intérieure, à 98,5 % avant l’extérieure), faute de quoi trois scénarios échouent. Mesures : chasse pneumatique en virage lent 5 mm à la limite, couple de colonne physique à 98 % du pic d’effort à 89 % du maximum (le bras de levier mécanique, chasse 0,165 rad, porte près de 90 % du couple : la physique seule allège de 10 à 15 % au plus), couple physique du virage le plus lent d’Imola 56,2 N·m.

## Aérodynamique

La silhouette du GLB rasterisée à 1 mm donne **2,082 m²** après normalisation et correction de l’empattement. Les porte-à-faux AV/AR mesurent 1,079 / 1,164 m. La garde de carrosserie minimale est de 55 mm hors roues. Dans la région `X ≤ −1,64 m`, `Z ≥ 0,92 m`, les nœuds 100 et 106 donnent une envergure de 1,803 m et un centre géométrique `[−2,135, 0, 1,085] m`. Les sondes de carte de 70/103 mm AV/AR sont des références estimées à partir de la géométrie, avec une marge le long du fond vers l’arrière. [Commande de mesure reproductible](../../../docs/aerodynamics.md#méthode-1--mesurer-dans-le-glb)

Le contact de la caisse avec le sol utilise 84 sondes `chassisGroundProbes` générées depuis le GLB par `tools/content/generate_chassis_probes.py` (pas final 0,43 m dessous, 0,80 m dessus).

- Le modèle 3D montre la voiture posée sur ses ressorts, alors que le solveur ajoute l’affaissement statique (43 mm à l’avant, 52 mm à l’arrière) : les 48 points situés sous 0,20 m sont relevés de `0,0475 − 0,00355·x` m par rapport au modèle. La garde mesurée à l’arrêt vaut alors 57 mm. À refaire après chaque génération des sondes : sans cette correction, le plancher frotte la route en virage, au freinage et à l’accélération.
- Elles suivent le fond plat et le splitter (57 à 63 mm sur le modèle posé), les boucliers, les bas de caisse et le dessus de la caisse, hors boîtes des roues élargies de 40 mm.
- Les 16 sphères ne traitent que les obstacles. Quatre sphères de passage de roue (rayon 0,20 m, bas à 6 cm du sol, ±1,44 m ; ±0,80 m AV et ±0,78 m AR) ferment l'enveloppe face à un mur : une roue y entre de 1,4 cm au plus avant tout contact de sphère, contre 14 cm sans elles.
- Elles suivent la carrosserie du GLB, hors volumes des roues (X de 0,91 à 1,59 m à l’avant, de −1,60 à −0,90 m à l’arrière, |Y| de 0,62 à 0,98 m).
- Le nez et les angles du bouclier avant atteignent X = 2,32 m avec un bas à 80 mm.
- Les angles arrière couvrent le bouclier jusqu’à X = −2,40 m et |Y| = 0,83 m, avec un bas à 140 mm au-dessus du diffuseur.
- Quatre sphères de flanc entre les roues atteignent la largeur de caisse (|Y| = 0,99 m) avec un bas à 180 mm, au niveau du bas de caisse latéral.
- Une sphère de fond plat centrée en `Y = 0` descend à 70 mm.
- Deux sphères de toit plafonnent à 1,19–1,20 m.
- Aucune sphère n’entre dans le volume des roues.

Porsche décrit un plancher surélevé à l’avant, un fond lisse, un diffuseur arrière et un aileron à attaches en col de cygne. La carte de jeu représente le splitter, le fond et l’aileron passif ensemble. Elle est synthétique. Le corps vaut `CD = 0,32`, `CL = 0`. La carte 5 × 5 ajoute `C_appui = 0,65–1,03`, `CD = 0,158–0,193` et 37,5–47 % de balance avant avant correction des écopes. Hors sol les coefficients du paquet valent 0,32 d’appui et 0,15 de traînée. Le décrochage de plancher commence à 43 mm et le rattachement prend une constante de 48 ms. Les réglages de roulis, de braquage, de lacet, de flexion et d’écopes sont des estimations consignées dans le manifeste. `rearDownforceScale` et `dragScale` règlent le paquet autour de la position de référence de l’aileron. [Porsche Motorsport](https://newsroom.porsche.com/en_AU/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29225.html) · [Manifeste et cellules de la carte](vehicle.json)

## Écran du tableau de bord et réglages du cockpit

L’écran `DISPLAY_243` (maillage 2 × 2 de 0,246 × 0,093 m, matériau `DISPLAY` aux UV de 1,125 à 1,885 en V) reçoit une image de 1024 × 390 px dessinée par le jeu (`dashboardDisplay` de `vehicle.json`, entièrement décrit en JSON). La disposition suit le manuel iRacing de la 911 GT3 R (992), section « Dash Pages » ; les LED d’éclairage (barre de régime, ABS, TC, PIT) restent celles du modèle, décrites plus bas.

| Zone | Contenu |
|---|---|
| Colonne gauche, RACE 1 | MAP, AC, THR, FC1, OIL TEMP, OIL PRESS, WATER TEMP, WATER PRESS, TC-LA, TC-LO, ABS |
| Colonne gauche, RACE 2 | Idem, avec FUEL USED, FUEL P. LAP, FUEL PRESS et FUEL LEVEL à la place des quatre valeurs du moteur |
| Colonne gauche, QUAL | Idem, avec le temps de la spéciale (LAPTIME : chrono en direct pendant la course, temps final à l’arrivée, dernier temps avant un nouveau départ) à la place des valeurs du moteur |
| Centre | Vitesse, rapport, boîte des pneus (pressions en kPa au centre, températures aux coins : bleu sous la plage de service, vert dedans, rouge au-dessus) |
| Colonne droite, RACE | LAP, LAPTIME (chrono en direct), TIME DIFF, PRED. TIME, BRAKE BIAS (écart à 50 %, barre 3 s après un changement) |
| Colonne droite, QUAL | TIME DIFF avec barre d’écart (centre = meilleur temps, ±1 s au bord), LAP, BRAKE BIAS |
| Surcouches | Limiteur de stand : écran vert (rouge au-dessus de la consigne), rapport, vitesse, consigne, régime en haut. Valeur modifiée : encadré bleu à droite. Carburant bas : encadré rouge à droite |

Écarts avec le manuel : les pressions d’huile, d’eau et de carburant ne sont pas simulées (tirets) ; AC et FC1, « inopérants » dans le manuel, valent 0 ; la spéciale n’a qu’un tour, donc LAP vaut 1, LAPTIME est le chrono en direct de la spéciale (le temps final à l’arrivée, la course précédente de la session avant un nouveau départ) et PRED. TIME est le meilleur temps plus l’écart courant ; les températures sont en °C et les pressions en kPa. Le moteur coupé n’a pas d’écran dédié. Les teintes, les polices et les dimensions sont une **hypothèse**. Le BRAKE BIAS affiche l’écart à 50 % comme le manuel : avec une part de couple de freinage de 65,2 % (2 900 / 1 550 N·m), la valeur par défaut est 15,17 (la part de couple n’est pas la pression de circuit des voitures réelles).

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

Le boîtier de chronométrage Racelogic à droite de la planche de bord (`DISPALY_RACELOGIC_245`, quad de 0,080 × 0,026 m aux UV tournées d’un quart de tour) reçoit une image de 512 × 130 px, page `timer` décrite en JSON (`lapTimerDisplay` de `vehicle.json`, `uvTransposed`) : chrono en direct de la spéciale en blanc et écart au meilleur temps, affichés en chiffres sept segments italiques comme l’écran LCD du vrai boîtier (segments éteints visibles en filigrane ; « PrEt » avant le départ, « FIn » à l’arrivée). Son voyant est `LED_RACELOGIC_325`, décrit plus bas.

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
| `LED_LIGHTS_208` | éclairage d’ambiance, allumé moteur en marche | `engineRunning` | Tranché (plan 89) d’après le modèle : les lentilles avant `EXT_Glass_Emissive_Front` sont les phares ; les phares de nuit (`lamps.headlights`, ancres `HeadlightLeft/Right`) s’appuient sur elles. Cette LED d’ambiance reste un voyant de tableau de bord |

Sources : écran Porsche de 10,3″ avec enregistreur intégré et Bosch Race ABS (documentation publique de la 992 GT3 R) ; réplique de la 991.2 GT3 R avec voyants régime, PIT LANE, ABS, TC et LOW FUEL. Ces sources restent maigres : les rôles marqués *hypothèse* sont à confirmer sur la voiture réelle. La texture `INT_LED` ne contient que des lentilles neutres ; les régions UV distinguent les LED (par exemple `LED_LIGHTS_208` couvre u 0,42–0,73, comme les voyants 0 et 5), pas leur fonction.

Le moteur donne 9 050 tr/min comme point de passage de chaque rapport (la poussée du rapport inférieur reste supérieure jusqu’au début de limitation). Systèmes déclarés : `pitLimiter` 60 km/h, `fuel` (270 g/kWh, réserve 8 L), `engineThermal` (alarmes eau 112 °C, huile 145 °C).

## Direction et retour de force

Principe : voir « Principe : physique pure » dans [force-feedback.md](../../../docs/force-feedback.md).

| Réglage | Valeur | Source ou estimation |
|---|---|---|
| Chasse, inclinaison de pivot, déport, Ackermann | issus de `physics.suspension.front.kinematics` | aucun réglage en pentes (refusés avec `kinematics`) : voir « Suspension et cinématique » |
| Inertie ramenée au volant (`system.inertiaKgM2`) | 0,02 kg·m² | estimation : deux roues, pneus et fusées de 0,6 à 0,7 kg·m² chacune autour du pivot ÷ 13² (rapport `steeringRatio`) ≈ 0,008, plus crémaillère et colonne ≈ 0,012 ; la jante de la base n'est pas comptée |
| Frottement de crémaillère (`system.frictionNm`) | 0,07 N·m au volant (avant 0,5) | estimation : valeur de la Cup (plan 134), le frottement de 0,5 N·m (crémaillère à assistance hydraulique de GT3, 0,3 à 0,8 N·m, estimation) masque les petits signaux et la chasse réduite (29 mm) diminue le rappel ; volant lâché à remesurer |
| Assistance de direction (`steering.assist`) | `kneeNm` 40, `lowSlope` 0,35, `highSlope` 0 : 26 % de l'effort de crémaillère, 14 N·m maximum au volant | estimation : aucune valeur publiée ; assistance linéaire à saturation, calée pour un couple à 1 g de 15 à 18 N·m (avant 37,8) ; type d'assistance (hydraulique) lui-même estimé |
| Poids de la direction (`cockpit.steeringWeight`) | 0,49 (0,42 à la chasse de 29 mm) | estimation : le rappel de l'arrière au mélange 300 ms après +1° (4,1 N·m, 3,7 N·m avant la campagne) prime sur le couple à 1 g d'avant (0,19 × 37,8 = 7,2 N·m), qui monte d'environ 30 % ; plafond de 12 N·m tenu (pic du virage rapide 9,9 N·m) ; voir docs/force-feedback.md, « Rappel de l'arrière » ; à remesurer |
| Amortissement (`system.dampingNmsPerRad`) | 0,7 N·m·s/rad | estimation (assistance et crémaillère) ; réglé pour que le volant lâché se stabilise à 150 et 243 km/h sans avance de phase |
| Butée (`system.rackStopRampRadians`, `rackStopDampingNmsPerRad`) | 0,06 rad, 2 N·m·s/rad | défauts (butée logicielle d'origine) |

## Suspension et cinématique

La voiture roule sur la cinématique de double triangle (`physics.suspension.front|rear.kinematics`, côté gauche, droit par symétrie ; repère géométrique du véhicule, X vers l'avant, Y vers la gauche, Z vers le haut). **Tout ce qui suit est une estimation** : aucune cote d'ancrage n'est publiée.

- **Type de train** : double triangle superposé aux deux essieux. Hypothèse non sourcée (aucune fiche publique du train de la GT3 R consultée) : la 992 de série a un train avant à double triangle et un arrière multibras ; ce dernier est approché par un double triangle équivalent (limite du modèle, voir le README physique). À confirmer.
- **Cotes publiques utilisées** : empattement 2,507 m, voies 1,627 m (avant) et 1,600 m (arrière) ; rayon de roue 0,3475 m ; centre de roue à Y 0,8135 m (avant) et 0,8 m (arrière).
- **Estimées** : triangle inférieur à 0,15 à 0,16 m du sol et triangle supérieur à 0,51 à 0,52 m (rotules de pivot) ; ancrages au châssis à Y 0,30 et 0,33 m ; biellette de direction à 0,17 à 0,19 m, course de crémaillère 8,7 mm/rad de volant (butée 49 mm) ; combiné et biellette de barre en position à peu près verticale, rapport de levier du ressort environ 0,67 à l'avant. Les ancrages donnent : chasse 0,165 rad, inclinaison de pivot 0,14 rad, déport 12 mm, carrossage statique -0,04 rad à l'avant et -0,035 rad à l'arrière, pincement statique de 0,06° sortant à l'avant et 0,12° rentrant à l'arrière (campagne « ressenti », estimation), Ackermann d'environ 0,42 (émergent). **Chasse mécanique au sol (campagne « ressenti »)** : l'axe de pivot passait par le centre de roue (chasse au sol 57,9 mm, `(x_axe_au_sol − x_centre_de_roue)`, axe `upperOuter` (1,2264 ; 0,51) / `lowerOuter` (1,2864 ; 0,15), pente −1/6 en X par m de Z, donc 1,3114 au sol contre 1,2535). Les neuf points avant de la tringlerie (triangles, biellette, ressort, barre) sont translatés de −0,029 m en X, `wheelCenter` et `wheelAxis` fixes : chasse au sol 28,9 mm, angle de chasse 9,46° inchangé, déport, carrossage, longueur de biellette et Ackermann (position de la biellette relative au pivot) inchangés ; le chargeur ne contrôle que des distances et l'écart de voie du centre de roue, tous inchangés. Valeur visée : 28 à 30 mm, **estimation** (décalage de moyeu non publié).
- **Raideurs** : raideur de ressort et de barre au combiné (rapport de levier appliqué), pour des valeurs à la roue de : ressort avant 83 kN/m, arrière 103 kN/m, barres 24 / 8 kN/m, amortisseur 6,5 kN·s/m. Combiné ressort 184,9 / 222,8 kN/m, amortisseur 14,5 / 14,1 kN·s/m, barre 33,9 / 11,3 kN/m. Le scénario « cinématique des véhicules » affiche les écarts à la voiture à roue coulissante (période de caisse, roulis, plongée, couple au volant, angles de braquage) et les borne.
- **Amortisseurs à quatre pentes et butées (estimations)** : Méthode (estimations, aucune courbe d'amortisseur ni butée publiée ; à mesurer sur banc ou télémétrie) : masse suspendue par roue = masse × répartition / 2 − masse non suspendue ; raideur de roulement `k_r = k_roue · k_pneu / (k_roue + k_pneu)` avec `k_roue = k_combiné · rapport²` ; taux d'amortissement de caisse `ζ = c_roue / (2 √(k_r · m_s))`, `c_roue = c_combiné · rapport²`. Avant : `m_s` 231,8 kg, `k_roue` 83,0 kN/m, `k_r` 63,8 kN/m (2,64 Hz), `ζ` linéaire d'origine 0,85. Arrière : 332,7 kg, 103,0 kN/m, 75,7 kN/m (2,40 Hz), 0,65. Loi au combiné (pentes en N·s/m, genou 0,05 m/s) : AV compression lente 14 500 (inchangée), rapide 5 800 (40 %), détente lente 20 300 (×1,4), détente rapide 9 140 (45 % de la détente) ; AR 14 800 (×1,05), 5 920, 20 720, 9 320. Le facteur de compression lente est 1,00 à l'avant (le `ζ` moyen est déjà à 1,02, plafond visé 1,0) et 1,05 à l'arrière ; `ζ` compression / détente : AV 0,85 / 1,19, AR 0,68 / 0,95 (moyenne 0,82). Énergie dissipée par cycle rapportée à l'ancienne loi linéaire, à 0,05 / 0,075 / 0,10 m/s au combiné : AV 1,20 / 0,97 / 0,86, AR 1,26 / 1,02 / 0,90 ; à 0,2 m/s 0,7 environ (c'est le but : moins de raideur hydraulique sur les chocs). Butée de compression : engagement à 0,90 de la course du combiné (exposant 3), effort à pleine course 12 000 N AV / 10 000 N AR, soit environ 2,5 fois la charge quasi statique maximale au combiné (9 560 / 9 730 N) moins le ressort à pleine course (11 770 / 14 390 N). Contrôle de non-engagement : compression statique 27,4 mm AV (29 % de 95 mm) et 31,7 mm AR (33 %) ; charge quasi statique maximale (appui `C_z·S` maximal de la carte aéro, 2,082 m², 1,03 et 0,375 à 0,47 de balance, 300 km/h soit 8,9 kN, plus 1,8 g de freinage à CG 0,45 m pour l'avant et 0,5 g de traction pour l'arrière) : 6,8 kN AV, 81 % de la course, et 7,0 kN AR, 68 %, sous l'engagement à 90 %. Hypothèses : rapport de levier constant sur la course (la fraction de course du combiné est prise égale à celle de la roue), appui = `C_z` de la carte × `areaM2`. À contrôler aux essais : position réelle de la butée sur les chocs de vibreur, `ζ` de caisse et de saut de roue ressentis.
- **Souplesses (estimations, aucune mesure publiée)** : frottement sec des amortisseurs `suspension.<essieu>.damperFriction` (loi de Dahl, 80 N à l'avant, 70 N à l'arrière, pré-glissement 0,3 mm) ; torsion du châssis `physics.chassis.torsion` (38 000 N·m/°, part d'inertie avant 0,45, amortissement d'environ 3 % du critique, ordre de grandeur public d'une GT3 à arceau 25 000 à 50 000 N·m/°) ; souplesse de train `physicsModel.<essieu>.mount*` (0,035 °/kN de pincement latéral avant (ouverture), −0,04 °/kN arrière, 0,02 °/kN de carrossage, 0,15 mm/kN de recul).
- Essais restants sur le Moza R12 V2 : vibreurs, freinage en courbe, compressions, transitions.

## Masses non suspendues et pneus

Masse et répartition statique à l’avant : 1 373 kg / 42 % (1 250 kg à vide + pilote 80 kg + demi-plein 43 kg). Masse non suspendue par roue AV / AR : 37 / 40 kg. Raideur radiale par pneu AV / AR : 275 / 285 kN/m. Amortissement radial par pneu AV / AR : 1 300 / 1 400 N·s/m. Ces valeurs combinent des données de référence et des estimations pour les composants, les pneus, la suspension et les collisions.

Composés (`physics.tires.compounds`) : `slick` (valeurs ci-dessus) et `wet` (pneu pluie). **Estimations de simulation**, sans donnée du manufacturier, confiance faible : adhérence sèche × 0,80 ; μ latéral et longitudinal mouillés × 1,4 ; fenêtre 40–75 °C, `hotGripLoss` 0,45, `wearRate` 0,006, capacité thermique 6 500 J/°C ; sculptures 3 mm, évacuation 0,4 mm. Multiplicateurs `tarmacWet` : slick 0,30 / 0,31 (long / lat), pluie 0,662 / 0,56 (voir « Calibrage réel (mouillé) »).

### Plats de pneu (valeurs estimées)

`flatSpotDepthMmPerMJ` = 4,5 mm/MJ et `flatSpotMaxDepthMm` = 3 mm, identiques à l'avant et à l'arrière. Ce sont des estimations de comportement, sans donnée de manufacturier, réglées sur trois cibles : un blocage franc de 0,5 s à 180 km/h laisse un plat de 0,2 à 0,5 mm (mesuré 0,336 mm), un blocage de 1,5 s un plat d'au moins 1 mm (mesuré 1,147 mm), et l'ABS au niveau par défaut ne laisse aucun plat au-delà de 0,05 mm sur un tour d'Imola de l'IA (mesuré 0,012 mm). Coût du calcul du plat à 4 000 Hz : environ 5 % du temps de pas. Scénarios : `valeurs livrées de la Porsche` (blocage de 0,5 s et de 1,5 s), `plats de pneu : coût par pas` et `IA : tour d'Imola piloté par le module d'IA` (relevé du plat maximal).

### Carcasse et carrossage (valeurs estimées)

Les slicks utilisent des facteurs hors piste estimés par essieu : herbe 0,85, terre 0,90, gravier, sable et vibreur 1,00 ; ils restent à calibrer.

Aucune donnée de manufacturier : valeurs d'estimation pour une GT3 sur slicks, à affiner par télémétrie.

| Paramètre | Avant | Arrière | Remarque |
| --- | --- | --- | --- |
| Carrossage statique | −0,04 rad (−2,3°), axe de roue de la cinématique | `staticCamberRadians` −0,035 rad (−2,0°) | négatif = haut vers l'intérieur ; plage GT3 usuelle −3 à −4° / −1,5 à −2,5° : l'avant est volontairement plus faible, −0,06 rad avec −0,6 rad/m fait échouer la cohérence 400 / 4 000 Hz du blocage et l'A/B Mz(α) |
| Pente de débattement | issue de la cinématique du double triangle (pas de réglage dédié) | idem | plus de carrossage négatif en compression |
| Poussée de carrossage | `physicsModel.front.camberThrustPerRad` 0,3 | 0,3 | rad⁻¹ ; estimation (plan 120, prompt 08 : clé migrée de `tires.*Model`, le carrossage agit désormais en mode `physicsModel`) ; 2 (valeur « typique » du schéma) fait passer le couple à 98 % du pic latéral de 88 % à 98 % et le délai de Mz de 12,5 à 190 ms : trop fort pour un pneu de course |
| Optimum de μ | `camberOptimumRad` 0,05 rad | 0,05 rad | estimation ; μ = 1 à l'optimum (ancien facteur : 1 + L γopt², soit +1,25 %, perdu à la migration) |
| Courbure de μ | `camberCurvaturePerRad2` 5 rad⁻² | 5 rad⁻² | estimation ; μ(γ) = μ (1 − k (γ − γopt)²) : −1,25 % à γ = 0 |
| Déport de charge | `camberLoadShiftPerRad` 4 rad⁻¹ | 4 rad⁻¹ | chauffe et usure seulement |
| Relaxation longitudinale | `longitudinalRelaxationLengthMeters` 0,05 m | 0,05 m | 0,10 m fait échouer le roulage d'Imola (« chemins, vibreurs, stands et tour ») et 0,15 m empêche le départ arrêté du scénario du volant lâché |
| Carcasse latérale ressort-amortisseur | `carcassLateralDampingRatio` 0 (filtre du 1er ordre, 0,27 m) | 0 | **non activée** : à ζ = 1, le pas de volant monte de 12,5 à 25 ms, mais la continuité du braquage de l'IA à Imola (1,46 % des pas à la limite pour 0,5 % admis) et le plafond FFB d'Imola échouent ; à ζ = 0,7 le rappel au décrochage tombe de 20,5 à 11 N·m |

### Déformation visuelle des pneus

`visual.tireDeformation` utilise les valeurs par défaut du manifeste : gains radial, latéral et longitudinal à 1,0, `bulgeFactor` 0,6, `influenceAngleDegrees` 70°, `maxDeflectionFraction` 0,45, `smoothingSeconds` 0,015 s. Seul `tireMeshes` est renseigné (`GEO_TIRE_LF_12`, `GEO_TIRE_RF_45`, `GEO_TIRE_LR_23`, `GEO_TIRE_RR_34`, relatifs au groupe de roue). Géométrie mesurée sur le maillage du pneu : rayon extérieur R = 0,3535 m, rayon de jante Rb = 0,2489 m, largeur 2W = 0,3579 m. Valeurs mesurées en headless : déport latéral AVD en virage à gauche à 25 m/s +3,6 mm ; pic radial AVG sur un vibreur de 30 mm à 150 km/h 15,4 mm contre 11,3 mm en statique ; raideur latérale de carcasse effective `k_y` ≈ 618 kN/m. L’effet est discret aux gains par défaut ; `lateralGain` 2 à 3 l’accentue (essai en jeu à faire).

## Ralenti

Ralenti à 2 000 tr/min, calage à 650 tr/min. Estimation, faute de valeur publiée pour la 992 : [manuel de la GT3 R 2012](https://www.manualslib.com/manual/882094/Porsche-911-Gt3-R-2012.html) (p. 13), environ 2 200 tr/min ; [manuel de la 911 GT3 Cup 2017](https://www.carreracup.com.au/wp-content/uploads/2018/04/PA10_0289_Technical_Manual_GT3_Cup_991_MY_2017_V4_en.pdf) (p. 317), 2 000 ± 100 tr/min moteur chaud.

`engine.cylinders` : six cylindres à allumages réguliers (120°), taux de compression 13,3 (estimation). Écart entre cylindres 0,02, variabilité d'un cycle à l'autre 0,08 au ralenti et 0,015 à pleine charge : estimations, faute de mesures sur la voiture réelle.

## Arbres de transmission

`gearbox.driveshafts` : 19 000 N·m/rad, 12 N·m·s/rad, jeu total de 2,5°, vus aux roues. Estimations : deux demi-arbres d’acier, joints et boîte en série ; amortissement d’environ 1 à 2 % du critique (acier).

## Audio

Banque : la voiture utilise `audio/lm_911_992_gt3r.bank` (149 Mo). Sans `bank`, ou si la banque ne se charge pas, la voiture n'a pas de son moteur (vibrations seules). Les boucles `engineExt`/`engineInt` de cette banque sont muettes au-delà de 9 000 tr/min (mesuré avec `tools/fmod_bank_inspect`, pied à fond : niveau normal à 9 000, nul dès 9 010), alors que la voiture coupe à 9 250 : `audio.studioParameters.engineRpmScale` 0,97297 (9 000 / 9 250) envoie 9 000 tr/min au rupteur et 8 732 à la reprise, ce qui garde le rebond du limiteur audible et supprime le trou au passage des rapports (9 050). Hauteur du son environ 3 % plus grave. Scénario : `tests/RacingGame.Audio.Tests/Son/StudioAudioScenarios.cs`. Détails des rôles, paramètres et événements non branchés : [architecture audio](../../../src/RacingGame.Audio/README.md#fmod-studio-et-manifeste-véhicule).

Crissement : bloc `squeal` de chaque composé, slick 0,97 à 1,0 de saturation, pluie 0,85 à 1,0 (estimations à régler à l'écoute ; mode historique : 1,15 à 2,5 et 0,9 à 2,0). Modèle et mesure en virage : [Crissement des pneus](../../../src/RacingGame.Audio/README.md#crissement-des-pneus).

Vibrations d'habitacle (`audio.cabinVibration`, `studioCabinVibrationGain` 6), réglées pour le son d'un vibreur de circuit (claquement, martèlement et bourdonnement rapides et rythmés d'un pneu et d'une suspension raide qui frappent des arêtes surélevées) et à affiner à l'oreille ; l'AMG GT3 et la Cup reprennent ces valeurs. Mesure sur le vibreur rapide d'Imola (force de la roue avant gauche) :

- à 22 m/s, 88 % de l'énergie se trouve sous 40 Hz (mouvement de caisse, la « pulsation » lente) ; à 45 m/s la cadence des arêtes monte vers 40–80 Hz et les chocs ajoutent 10–20 % au-dessus de 80 Hz. `highPassHz` 70 retire le mouvement de caisse, qui rendait le son ronflant et écrasé (facteur de crête 1,7), et ne garde que les chocs.
- Trois résonances colorent les chocs : 85 Hz (le « thud » du plancher), 150 Hz (le claquement des panneaux) et 230 Hz (le bourdonnement de la cage), puis passe-bas à 380 Hz. La part de 120–250 Hz passe de 3 % à 45 % et le facteur de crête de 1,7 à 3,0 au premier vibreur d'Imola (22 m/s).
- Au-dessus de 200 Hz (physique à 400 Hz), la source ne contient rien : le bourdonnement demande une fréquence de simulation de 800 Hz ou plus.
- `exteriorGain` 3 compense l'atténuation de distance de la caméra poursuite (~1/3 à 6 m). `gainPerNewton` 6,5e-4 et `limiterCeiling` 0,9 (le plafond doit rester sous 1 : la sortie est bornée à ±1, au-delà elle écrête). Avec `studioCabinVibrationGain` 6, le vibreur d'Imola atteint le plafond du limiteur dès 22 m/s et le sature sur les chocs à 45 m/s.

## Mode nouveau (`physicsModel`)

Le manifeste livré porte le bloc `physicsModel` (révision 1, producteur `tables`) ; sa copie d'origine, sans bloc, est manifeste d'origine retiré (variants/2024_porsche_992_gt3_r.historique.json) (retour arrière, référence de `fingerprints/solver-m1.json`) ; `fingerprints/solver-m1.json` porte les empreintes du mode nouveau. Le bloc est celui de la variante du plan 108 (`variants/2024_porsche_992_gt3_r.physicsmodel.json`, A/B par `RG_PHYSICS_MODEL` ou `tools/content/physics-model-variant.ps1`) ; sources, incertitudes et résultats de la passe 1 : fichier `calibrage-gt3r` supprimé du dépôt (historique git : 0a6d8488).

- **Pneu** (AV / AR, `estimate`, ±25 à 30 %, aucune donnée de manufacturier) : `k_z0` 275 / 285 kN/m, masses non suspendues 37 / 40 kg, amortissement radial 1 300 / 1 400 N·s/m, brosse latérale 7,9 / 8,2 MN/m², longitudinale 6,3 / 6,6 MN/m², carcasse 515 kN/m latérale et 480 kN/m longitudinale, `c_ψ` 600 N·m/rad, freins `outboard`. Aucune valeur changée par rapport à la variante.
- **Train** : raideurs, amortissement et barres sont déjà au combiné ; aucune conversion (rapport de levier 0,670 AV, 0,680 AR : 83,1 / 102,9 kN/m à la roue, amortisseur 6,5 kN·s/m, barres 24,0 / 8,0 kN/m, identiques à la fiche). Le manifeste n'avait pas de clés de pivot (`steering.front`) : l'axe vient des tables dans les deux modes (chasse 0,165 rad, pivot 0,140 rad, carrossage -0,04 rad ; pincement nul à l'époque, désormais 0,06° sortant AV et 0,12° rentrant AR).
- **Crissement** : la saturation publiée est plafonnée à 1 (`min(u, 1)`) ; `squeal` du slick 0,97 à 1,0 et de la pluie 0,85 à 1,0 (estimations, à régler à l'écoute) ; la copie historique garde 1,15 / 2,5 et 0,9 / 2,0.
- **Assiette** : au repos 74,3 / 99,6 mm (carte aéro 70 / 103 mm, à 5 mm près) contre 58,0 / 83,4 mm à l'origine (`EstimateStaticRideHeight` prend le combiné pour une raideur à la roue) ; poids par roue et compressions identiques (28,0 / 32,5 mm). Plancher de 50,3 mm au freinage depuis 270 km/h (origine 34,1 mm).
- **Antipatinage et ABS** : la voiture en a ; aucun pilote de test à patinage limité n'est nécessaire (les commandes enregistrées tiennent leur trajectoire dans les deux modes).

### Qualification (cas retiré avec l'ancien mode)

Trains (raideurs à la roue à 5 % de la fiche, axe de direction), assiette, pompage (2,56 Hz contre 2,54 Hz), freinage en appui (a_y établie identique, dérive arrière à 0,6° près), freinage droit 150 km/h (1,27 g, tangage -0,66° contre -0,67°), direction (couple de colonne à 5 % de l'origine, angles de roue à 0,01 %), montes slick et pluie (a_y R 100 m sec 1,48 et 1,24 g contre 1,53 et 1,21 g ; mouillé R 60 m 0,61 et 0,89 g contre 0,62 et 0,93 g), transition sec/humide avec ABS (slick 1,62 g puis 0,54 g contre 1,57 et 0,53 g), commandes enregistrées (six manœuvres ; le slalom à la limite comparé sur 11 s). Bandes de `targets/2024_porsche_992_gt3_r.json` (banc réel, banc de limite, calibrage réel sec, mouillé, QSS) tenues, sauf W9 ; aucune source publique nouvelle, aucune cible modifiée.

### Écarts et issues

- **W9** (pluie H3, ratio de freinage 220/80 km/h, bande `sourced` [0,7 ; 0,96]) : recalé à 0,931 par `evacuationMm` 0,3 du pneu pluie (0,962 à 0,4 mm une fois la résistance au roulement effective, qui ajoute la même décélération au sec et au mouillé). L8 (0,953), L10 (140°) et F1 (36,2 N·m) restent hors bande `estimate` dans les deux modes (inchangé).
- **Tour d'IA à Sebring** : le tour de vérification de la carte de gomme (`gomme Sebring`) et le tour de la fiche cible comportementale sortent en tête-à-queue au nœud 1113 en mode nouveau (référence quasi-statique 121,9 s, tour invalide) ; le g latéral établi à 220 km/h (1,64 g) ne dépasse pas celui à vitesse inférieure (1,65 g). **Rattaché** à la revue du parc (prompt 09) : ces contrôles lisent le manifeste d'origine (`porscheLegacyPath` dans `Program.cs`) tant que l'IA et la carte de gomme ne sont pas recalés sur le mode nouveau ; aucune trajectoire optimale n'est versionnée à recalculer.
- **Traces de gomme** (`SkidMarkSettings`, départ 1,2) muettes en mode nouveau (la saturation est plafonnée à 1), comme pour l'AMG et la Cup : le contrôle `traces de glisse` lit le manifeste d'origine ; à traiter au prompt 09.
- **Contrôles du solveur historique** lisant désormais le manifeste d'origine : modèle de pneu injecté (`frontière du modèle de pneu`, défaut de simulation, `angle de saturation selon la charge`, carcasse), vent (physique, IA par orage), adhérence mouillée, IA mouillée, adversaires indépendants (la phase de sous-cadence du mode nouveau dépend de l'indice de grille). Les cas « physique : » H posent leur bloc sur ce même manifeste. L'hôte injecte son défaut sans bloc (`SimulationFaultScenarios`) ; les rejeux de `FrontiereRejeuScenarios` portent la signature du mode nouveau.
- Fuite au sol de 26 mm mesurée par la cinématique (identique à l'origine) contre les 12 mm de déport de la fiche : même axe dans les deux modes, non corrigé.
- `physique : MO1` (monte à bloc de pneu propre), `json : empreintes`, échecs keychain/peluche et `frontière :` : préexistants, inchangés.
- Essai en jeu à Sebring et comparaison répétable à Daytona : à faire (aucun essai en roulage ici).

## Calibrage réel (sec)

Bandes D1 à D10, P1, P2 de `targets/2024_porsche_992_gt3_r.json`, mesurées par `--calibrate-real 2024_porsche_992_gt3_r --group dry` (P1 : `--group qss`). Toutes sont dans leur bande, dont D6 0,219 °/g ([0,2 ; 1,5]) ; QSS Imola sec, slick : 101 s (P1 [99 ; 103]), P2 272 km/h ([260 ; 275]).

| Réglage | Valeur retenue | Bandes touchées | Mesure |
|---|---|---|---|
| `rearModel.nominalLoadNewtons` (équilibre) | 4000 N : le pneu arrière sature plus tard, un peu plus de sous-virage | D6, D7, D5 | D6 0,219 ; D7 0,332 ; D5 89,1 m |
| `massComponents[chassis].inertiaKgM2` z (transitoire) | 1500 kg·m², masse totale inchangée | D8, D9, D10 | D8 0,106 s ; D9 1,32 % ; D10 0,072 s |

Réglages refusés, avec la contrainte qui les écarte :

- `peakSlipAngleDegrees` du slick avant à 9, 10 ou 11° (D6 0,253 à 0,341) : casse le scénario « composé de pneu par essieu » (profil sec codé à 8°).
- `frontModel.nominalLoadNewtons` de 2500 à 2900 N (D6 0,27 à 0,35) : « pneus pluie » échoue (sortie du cercle à 92–103 s).
- `rearModel.nominalLoadNewtons` de 4300 à 5000 N (D6 0,33 à 0,37) : « gomme : adhérence en virage établi » sort de sa borne (gomme sèche 101,5 à 101,8 % pour 102 % minimum) et la référence de « frontière : équivalence pneus » change ; à 5000 N, D8 0,098 s et « pneus pluie » échoue (bande à 44 °C).
- `antiRollRateNPerMeter` avant de 50000 N/m (D6 0,193) ou 90000 avant / 2000 arrière (D6 0,254), et `lateralRelaxationLengthMeters` du slick avant à 0,33 m (D8 0,095, mauvais sens) : sans gain.

## Calibrage réel (mouillé)

Bandes W1 à W16 de `targets/2024_porsche_992_gt3_r.json`, mesurées par `--calibrate-real 2024_porsche_992_gt3_r --group wet` (W12, W13 : `--group qss`). `WetnessReferenceMeters` : 0,28 mm (constante du code, voir [Constante d'eau](../../../docs/calibration-references.md#constante-deau-wetnessreferencemeters-h0)).

| Réglage | Valeur retenue | Bandes touchées | Mesure (latéral / frein) |
|---|---|---|---|
| slick `tarmacWet` multiplicateurs long / lat | 0,30 / 0,31 | W1, W3, W5, W11 | W1 0,87 / 0,80 ; W3 0,54 / 0,44 ; W5 0,41 / 0,33 |
| pluie `tarmacWet` multiplicateur lat (long 0,662) | 0,56 | W2, W4, W6, W7, W16 | W4 lat 0,61 ; W6 lat 0,56 ; W7 lat 0,55 ; rapport pluie / slick mouillé latéral 1,445 (« pneus pluie » : 1,4 ± 0,05, d'où le 0,31) |
| pluie `evacuationMm` | 0,3 | W8, W9, W10, W7 frein, W16 | W8 1,07 ; W9 0,931 ; W10 0,872 ; W7 frein 0,366 |

W16 0,774. Balayage de `evacuationMm` (loi `Aquaplaning` graduée par l'épaisseur, résistance au roulement effective) : 0,4 mm donne W9 0,962 (hors bande) et W16 0,636 ; 0,35 mm donne W9 0,946 et W8 1,09 ; 0,3 mm éloigne W8 de son bord (1,12). `aquaplaningSpeedMps` du bloc `tarmacWet` n'a pas d'effet en mode nouveau (W9 inchangé de 35 à 38 m/s). Sans effet sur W10 : `slidingVelocityScaleMps` (1 et 12) et `loadSensitivity` du pluie (0,15). Points ouverts :

- W12 0,374 (bande [0,08 ; 0,3]) et W13 0,732 (bande [0,15 ; 0,65]) : hors bande, estimées, validation sans réglage.

## Sources des valeurs

Recherche web du 2026-12-01. Cibles `sourced` : P1, W8 à W11, W15, E6 ; `validated` : L1, L5, L6, L11 (essai en jeu) ; le reste de `targets/2024_porsche_992_gt3_r.json` est `estimate`. Seules les valeurs ci-dessous ont été trouvées. Rapports, pont, régime maxi, voies, répartition des masses, freins, appui, traînée, 0-100, pointe, télémétrie Imola, pneu slick et effort de direction : introuvables dans des sources publiées, donc non renseignés.

| Grandeur | Réel (source) |
|---|---|
| Masse | 1 250 kg à vide, sans pilote ni essence (homologation FIA, table SRO ; Porsche, stuttcars.com), soit 1 373 kg en ordre de course : cible E6 |
| Puissance | jusqu'à 416 kW / 565 ch selon BoP (Porsche ; stuttcars.com) |
| Cylindrée | 4 194 cm³ (stuttcars.com) |
| Empattement | 2 507 mm (Porsche ; stuttcars.com) |
| Réservoir | environ 117 L, cellule FT3 (stuttcars.com) |
| Pneus de transport | 30/68-18 avant, 31/71-18 arrière ; jantes 12,5 J x 18 avant (stuttcars.com) |
| Pole LMGT3, Imola 2024 | 1:42.365, Manthey PureRxcing, Hyperpole (Wikipedia, FIA) : cible P1 |
| Longueur d'Imola | 4,909 km (site officiel de l'autodrome via visitareimola.it ; formula1.com) ; dénivelé : 30 m non officiel, non retenu |

Sources consultées :

- Fiche de lancement, Porsche Motorsport, 2022, https://newsroom.porsche.com/en/2022/motorsports/porsche-911-gt3-r-generation-992-customer-racing-car-premiere-29201.html (cité par la recherche, non rouvert).
- Porsche 911 GT3 R (992.1) 2023-2025, Specifications and Performance, stuttcars.com, https://www.stuttcars.com/porsche-911-gt3-r-992-1-2023-2025-specifications-performance/.
- 2024 6 Hours of Imola, Wikipedia, https://en.wikipedia.org/wiki/2024_6_Hours_of_Imola.
- WEC : Fuoco claims Imola pole, FIA, 2024, https://www.fia.com/news/wec-fuoco-claims-imola-pole-leading-ferrari-1-2-3-home-soil (cité par la recherche, non rouvert).
- Autodromo Enzo e Dino Ferrari, https://visitareimola.it/eng/autodromo-enzo-e-dino-ferrari (cité par la recherche).

## Ligne droite

Mesures `--calibrate 2024_porsche_992_gt3_r`, bandes E1 à E6 de `targets/2024_porsche_992_gt3_r.json` (toutes `estimate` sauf E6).

| Réglage | Valeur | Source ou calcul |
|---|---|---|
| `massComponents[chassis].massKg` | 1250 kg (total roulant 1373 kg, E6 [1332 ; 1414]) | Masse d'homologation : voiture vide, sans pilote ni essence ni lest (FIA, annexe J, art. 257A ; table SRO) ; bande ±3 % ; demi-plein de 43 kg conservé par convention |
| `gearbox.efficiency` | 0,96 | estimation : boîte à crabots séquentielle et pont, 0,95 à 0,97 usuel en course |
| `gearbox.finalDriveRatio` | 4,00 | rapport de pont non publié : estimation, plage de choix d'un pont de course (±5 %) |
| `gearbox.forwardRatios[5]` (6e) | 1,030 | rapport non publié : estimation ; étagement 1,41 / 1,27 / 1,23 / 1,18 / 1,19 ; la pointe est limitée par la puissance, plus par le rupteur |

Résultat : 0-100 3,39 s, 0-200 9,12 s, 100-200 5,73 s, pointe 281 km/h (P2 estimée [260 ; 275], dépassée), SCx de roue libre 1,00 m² (environ 0,15 g à 200 km/h). Moteur, traînée et pneu non réglés (moteur : 416 kW à 8 750 tr/min conforme à la BoP).

## Pneu sec

Mesures `--limit 2024_porsche_992_gt3_r` (L1 à L7, bandes `estimate` guidant le réglage par exception) puis `--calibrate`. L1 à L7 sont dans leur bande aux deux essieux (L2 0,889 en bord de bande), D1 1,67 g et D2 1,79 g (aucun réglage de grip ni d'appui), E1 à E5 tenues (0-100 3,82 s, pointe 272 km/h), P1 100,7 s. La fiche `tools/content/tire_sheets/porsche_992_gt3r_dry.json` est alignée sur le manifeste (composé et paramètres de brosse des deux essieux), contrôlée par `tools/content/tire_sheet.py --check` ; ses courbes Mz viennent de la brosse discrétisée (MzRatio 0,38 à l'avant à charge nominale). Le freinage (`brakeSlip` 0,16), le grip et la sensibilité à la charge sont ceux du manifeste, sans réglage.

| Réglage | Valeur | Mesure | Source ou calcul |
|---|---|---|---|
| `compound.front.lateralSlidingGripFraction` | 0,80 | L2 0,889 (av et ar) ; L10 134° | estimation : un slick GT garde 85 à 95 % de son effort latéral au double de la dérive du pic (Pacejka, Tire and Vehicle Dynamics, chap. 3) |
| `compound.front.tractionSlip.peakSlipRatio` | 0,13 | L6 0,130 ; L7 0,897 ; E1 3,82 s | estimation : le pic longitudinal d'un slick de course se situe à 8-13 % de glissement ; 0,12 portait L9 à 0,944 contre 0,932 à 0,13 |

## Limites connues

Cibles, bandes et écarts communs aux trois voitures (L9, L10, F1, tour lancé du pilote, T10) : [Références de calibrage](../../../docs/calibration-references.md#écarts-connus).

- Cibles de `src/RacingGame.Harness/targets/2024_porsche_992_gt3_r.json` : 59 cibles, 11 bloquantes (7 `sourced`, 4 `validated` : L1, L5, L6, L11), 48 `estimate` (D1-D10, P2, W1-W7, W12-W14, W16, E1-E5, T1-T10, F1-F3, L2-L4, L7-L10, L12), bandes non confirmées par une source de course.
- L10 (angle de volant à 2·α_pic, [10-60] °) : 134 °, hors bande, cible contestée : 2·α_pic moins la dérive à 0,95·a_y max fait environ 11 ° de dérive d'essieu, soit plus de 100 ° de volant à 13:1 ; aucune source de course ne corrige la bande.
- L9 (couple à a_y max / couple maximal) : 0,932 contre [0,40-0,90] (avant la chasse au sol de 29 mm, à remesurer) : le bras de levier mécanique portait l'essentiel du couple de colonne, aucune valeur de la plage réelle (chasse de pivot 5 à 9,5 °, exposant de décroissance, fraction de chasse en glisse (paramètres retirés au plan 123)) ne l'amène dans la bande. Même cause que le volant qui s'allège peu avant la glisse avant (essai en jeu du 2026-12-02).
- F1 (couple de colonne à 1 g, R 80 m) : 37,8 N·m contre [5-25] avant la campagne « ressenti » ; depuis chasse au sol 29 mm et assistance (estimation 15 à 18 N·m), non remesuré. Chasse au sol portée à 40 mm (décalage du moyeu de +11 mm de la tringlerie avant, estimation) pour le rappel de l'arrière : couple de colonne à 0,4 g +16 %, L9 du scénario d'alignement 93 % du maximum.
- Perte de l'arrière peu perçue (essai en jeu) : L2, L7 et L12 sont dans leur bande, aucune mesure ne couvre la transmission de la perte de l'arrière au couple de colonne ; rien retouché.
- Chasse de pivot, rapport de pont et 6e : estimations (pont et rapports non publiés).
- Plan 119, chasse mécanique et direction (recherche web) : aucune valeur publiée de chasse, de frottement de crémaillère ni d'assistance pour la 992 GT3 R. Seuls repères indirects : chasse de 7 à 10° sur des 991 GT3 de route et de piste (messages de propriétaires, Rennlist, sans spécification Porsche), compatible avec la chasse de la cinématique ; `steering.system` reste une estimation, rotules non déplacées, aucun écart signalé au-delà de l'incertitude. La Mercedes AMG GT3 et la Cup (copie de la GT3 R) suivent la même conclusion.
- Tour lancé du pilote à Imola : 2:27,565, soit 46,5 % au-dessus du QSS (P1 100,7 s dans la bande) ; écart du pilote (pneus froids, survirage au freinage), pas de la voiture.
- T10 (vitesse mini Variante Bassa) : non mesurable, le profil n'y a pas de minimum de vitesse. A1-A4 (ABS, antipatinage) : pas de cible, aucune source.
- Essais matériels restants (base Moza R12 V2) : vibration à l'arrêt, niveau du couple à 1 g, cadence de 360 Hz, résolution du codeur ; essais en jeu à refaire.

## Attribution du modèle

[2024 Porsche 992 GT3 R](https://sketchfab.com/3d-models/2024-porsche-992-gt3-r-b76c9b2ae2d548c3869426eac4ab8a19) par [Dave Love](https://sketchfab.com/Tyler_Dave), sous licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Adaptations pour RacingGame décrites ci-dessus.

## Sillage

- `aeroMap.wakeSensitivityFront` 1.5, `wakeSensitivityRear` 1.0 ; `VirtualOriginFactor` 4 (défaut, non modifié).
- Mesuré à 200 km/h en suivant une voiture identique à 10 et 20 m (nez-queue) : perte d'appui totale 20.4 % et 15.9 %, gain de traînée 13.1 % et 10.2 % (S·Cx publié par le solveur 1,035 m²). Scénario « calibrage A5 ».
- Source : estimation de catégorie GT3 (sensibilité par défaut, contrat de calibrage aéro). Incertitude : ± 5 points de perte d'appui ; confiance `estimate`, aucune donnée publiée ni télémétrie de suivi.

## Groupe motopropulseur

Sources : S1, S2, S8 à S12 (liste sources.md supprimée du dépôt, historique git : 0a6d8488). Aucune mesure exécutée au prompt 11 : valeurs sourcées ou estimées, non ajustées sur une voiture complète. Essais G1 à G6 et B1 à B3 à lancer par `./tools/test.ps1 -Palier unit -Only PowertrainBench` (banc de calibrage du groupe motopropulseur).

| Paramètre | Valeur | Source | Incertitude / statut |
|---|---|---|---|
| Cylindrée, course | 4,194 L ; course 81 mm | S8, catalogue Cup extrapolé | ± 3 mm ; estimation |
| Frottements A, C, D, PMEP | A 0,4 bar ; C 0,04 bar/(m/s) ; D 0,0025 bar/(m/s)² ; PMEP 0,6 bar (FMEP total ≈ 3,6 bar au rupteur, cohérent avec l'ancien frein moteur de 122 N·m) | S1, S2 ; G2 non exécuté | A ± 0,15 ; estimation |
| Inertie moteur | **0,125 kg·m²** (0,27 avant la campagne « ressenti ») : même famille de moteur que la Cup (0,112), cylindrée et alésage supérieurs de 5 % environ ; plage 0,10 à 0,16 ; G3 non exécuté | estimation, voir « Identité de la voiture » | estimation |
| Rapports, pont | inchangés (3,167 à 1,03 ; 4,0) | S8 | estimation ± 3 % |
| Rendement | 0,96 ramené à 0,95 (borne haute de 0,92 à 0,95, boîte à crabots) | littérature | estimation |
| Couple de frein | inchangé : 2 900 / 1 550 N·m | catalogue d'étrier non retrouvé | ± 15 % ; estimation |
| Frein thermique | disque fonte/acier, c 480 J/kg·K, h0 20, 8·v^0,8, ε 0,8, f 0,9 ; μ 0,40 à 20 °C, 0,45 de 150 à 450 °C, 0,25 à 650 °C, μ nominal 0,45 ; disque 9 / 7 kg, surface 0,14 / 0,115 m² | S12, catalogue non retrouvé | ± 15 % ; estimation |

Reste à faire : essais G1 à G6 et B1 à B3, contrôles (accélération, Vmax, distance de freinage, température sur relais), contrôle de la courbe d'assistance D1 (non touchée, aucune valeur sourcée), régénération de l'empreinte `solver-m1.json` de la voiture, essai en jeu à Sebring (relais de dix tours : température des disques, distance de freinage au virage 1 aux tours 1, 5 et 10, récupération après un tour lent). Écarts de contrôle à consigner ici après exécution ; aucun `ECART` n'a pu être relevé ni résolu faute d'exécution.

## Identité de la voiture (campagne « ressenti »)

Convention de l'axe de roue (`wheelAxis`), vérifiée dans `KinematicPose` : carrossage = −asin(z/|axe|), négatif quand le haut de la roue penche vers l'intérieur (z > 0 à gauche, donc [0, 0,9992, 0,04] = −2,3°, cohérent avec `camberOptimumRad` 0,05 rad = 2,9° de carrossage négatif optimal) ; pincement = atan2(x, y), positif pour un pincement rentrant (x > 0 à gauche ; la roue droite est le miroir de la pose).

- Pincement ajouté, par roue : avant [−0,00105, 0,9992, 0,04] soit 0,06° sortant ; arrière [0,0021, 0,9994, 0,035] soit 0,12° rentrant. Estimation de pratique GT3 (aucun manuel public trouvé). Le glissement statique de 1 à 2 mrad par roue annule son effet latéral d'une roue à l'autre ; la traînée induite est sous 1 N. Le modèle de pneu à brosses le supporte sans cas particulier ; à contrôler en jeu (centrage du volant, stabilité au lever de pied).
- Inertie moteur : 0,27 → 0,125 kg·m². `engine.dynamics.inertiaKgM2` est l'inertie côté moteur de l'embrayage (la formule du pas d'intégration utilise `dt / inertie` pour l'accélération du moteur ; l'arbre d'entrée de boîte est séparé, `gearbox.inputInertiaKgM2`). Elle comprend vilebrequin, volant, face menante d'embrayage, amortisseur et accessoires. Une GT3 à volant allégé et embrayage multidisque tourne à 0,10 à 0,16 ; 0,27 correspondait à un volant de série bimasse, sans rapport avec la GT3 R. Conséquence : le moteur monte en régime plus de deux fois plus vite à vide (environ 37 000 tr/min/s à 490 N·m contre 17 000), les reprises de régime au rétrogradage et au passage de vitesse suivent mieux le talon-pointe. Estimation ; G3 non exécuté.
- Freins : disques acier de la catégorie GT3 (390 mm AV) ; diamètre et étriers exacts de la 992 GT3 R non retrouvés dans une source publique (recherche faite). Couples 2 900 / 1 550 N·m, masses 9 / 7 kg : estimation conservée. Température : de 250 à 80 km/h, 1 373 kg, 2,97 MJ dont 65 % à l'avant, fraction 0,9 : +202 K sur un disque avant, +139 K sur un arrière (borne haute sans aide de l'appui et de la traînée). Réaliste, aucune donnée modifiée.
- Différentiel arrière : précharge 110 N·m, rampes 80° / 84° (blocage 17,6 % / 10,5 %), estimation. Les trois sensibilités du bloc `differentials.rear` ne servent qu'au différentiel central : **copie assumée**.
- Boîte et embrayage (durées de passage, chaleur d'embrayage, assistance de décollage) : **copie assumée** entre les trois voitures GT3 ; la capacité d'embrayage de 780 N·m (1,6 fois le couple maxi) est propre à la voiture. Sources : Porsche donne une boîte séquentielle à six rapports à crabots dérivée de la Cup ([Porsche Motorsport](https://motorsports.porsche.com/usa/en/category/cars/911-gt3-r-992)).

## Ressenti pneu (campagne ressenti, valeurs estimées)

Toutes les valeurs ci-dessous sont des **estimations de simulation**, sans source publique vérifiée ni mesure ; elles restent **à mesurer** (télémétrie ou essai en jeu).

| Paramètre | Avant | Arrière | Remarque |
| --- | --- | --- | --- |
| `coldGripFloor` | 0,90 | 0,92 | était 0,95 ; part thermique à 20 °C ; avec la pression à froid (1,45 bar, facteur latéral 0,92), l'adhérence de départ vaut environ 0,83 / 0,85 de l'adhérence chaude ; l'arrière chauffe plus vite et part un peu plus haut (sous-virage à froid, stable) |
| `coldGripCurveExponent` | 1,5 | 1,5 | courbe lisse sans cassure à l'entrée de la fenêtre (65 °C) ; absente = montée linéaire |
| `physicsModel.<essieu>.pressureGripLateralLinear / Quadratic` | 0,06 / −1,0 | 0,06 / −1,0 | optimum vers 2,0 bar (pression chaude établie), −2,2 à −2,4 % à ±0,3 bar |
| `pressureGripLongitudinalLinear / Quadratic` | 0,05 / −0,8 | 0,05 / −0,8 | −1,7 à −2,0 % à ±0,3 bar |
| `camberAligningMomentArmMeters` | 0,015 m | 0,015 m | couple de carrossage, `Mz = ∓ k γ Fz (1 − saturation)` |
| `tarmacWet.loadSensitivity` (slick et pluie) | 0,12 | 0,12 | était 0 ; proche du sec (0,15) |
| `peakSlipAngleDegrees` (slick) | 6,5° | 6,5° | était 8° ; valeur déclarée seulement, l'angle de pic de la brosse (6,4° mesuré hors jeu à la charge nominale) vient des raideurs, inchangées |

## Effets transitoires (campagne « physique 4 », 23 décembre 2026)

- **Retard d'écoulement de l'appui** : `aeroMap.flowLagLengthMeters` 3,0 m (longueur du fond plat et du diffuseur, de l’ordre de l’empattement de 2,51 m). Le coefficient de la carte, la balance et les facteurs de sillage rejoignent leur valeur permanente avec une constante L / V (exponentielle exacte, vitesse plancher 10 m/s) ; la pression dynamique n'est pas retardée, et l'état permanent, donc les appuis et la vitesse de pointe, ne change pas. Valeur **estimation** : aucune mesure publique du temps de réponse de l'appui à l'assiette.

- **Carburant mobile** : `fuel.slosh`, réservoir de 0,80 × 0,62 × 0,25 m (124 L bruts pour 117 L utiles ; cote estimée, la cellule FT3 n'est pas cotée publiquement), masse mobile 8 % du carburant à mi-niveau (3,4 kg), amortissement 0,85. Mousse et cloisons des réservoirs de course : effet fortement amorti et modeste, mesuré sur le lacet d'un braquage de 0,025 rad à 45 m/s (écart maximal de l'ordre de 1 % ; réservoir plein ou vide : identique au bit). Toutes valeurs **estimation** : aucune donnée publique de ballottement.

- **Inertie des bras de suspension** : non ajoutée. Ce fichier ne ventile pas la masse non suspendue (`unsprungWheel.massKg`, estimation) : aucune masse de triangle, de biellette ni de pousseur n'est publiée pour cette voiture. Ramenée à la roue (environ le tiers de la masse d'un bras), l'inertie des bras vaudrait 1 à 2 kg, soit moins de 5 % de la masse de roue, sous l'incertitude de ± 25 % de cette estimation, et se confond avec un recalage de `massKg` : l'ajouter à part compterait deux fois ce que ce calage absorbe. À reprendre si une ventilation publiée des masses de roue apparaît.

## Réglages du garage

Bloc `setup` du manifeste : bornes et pas des réglages proposés dans la page **Réglages** du launcher (pression à froid, ressorts, barres antiroulis, amortisseurs, carrossage, pincement, hauteur de caisse aéro, aileron arrière, précharge du différentiel, répartition de freinage de base, rapport final, troisième ressort). Les **plages sont des estimations** : aucune source publique vérifiée, centrées autour de la valeur d'origine du manifeste (±10 à ±40 % selon le réglage). Les valeurs d'origine ne changent pas. Les amortisseurs à quatre pentes et le troisième ressort n'apparaissent dans le garage que lorsque le manifeste porte ces données physiques (blocs `hydraulicDampers` et `heaveSpring`). La hauteur de caisse décale la hauteur lue par la carte aéro, pas la géométrie de suspension ni le centre de gravité. À mesurer : effet réel de chaque plage au volant, plages jugées trop larges ou trop étroites.
