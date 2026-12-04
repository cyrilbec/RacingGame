# Mercedes-AMG GT3 Evo — Spécifications

> Squelette M0 : `physics` recalé par M3 (sauf blocs M6). Chaque lot remplit sa section.

## Références constructeur

Configuration de référence : Mercedes-AMG GT3 Evo (2020 et après), hors BoP, moteur M159 6,2 L à son niveau d'homologation « plein » (550 ch, 650 N·m).

| Donnée | Valeur | Statut |
|---|---|---|
| Moteur | V8 6,2 L atmosphérique M159, carter sec (cylindrée 6 208 cm³) | Constructeur ; la page Haupt Racing donne 6,3 L pour la GT3 d'origine |
| Puissance / couple | ≈ 550 ch (405 kW) à 7 300 tr/min ; ≈ 650 N·m à 4 800 tr/min, selon BoP | Constructeur (via Haupt Racing) |
| Régime maximal | 7 600 tr/min (coupure), ralenti 1 200 | Estimation |
| Masse | « moins de 1 285 kg » selon BoP : 1 205 kg à vide + pilote 80 kg = 1 285 kg | Constructeur ; répartition à vide estimée |
| Dimensions | 4 746 × 2 049 × 1 238 mm | Constructeur (via Haupt Racing) |
| Empattement | 2,63 m (base AMG GT ; l'Evo peut différer) | Estimation |
| Voies AV / AR | 1,665 / 1,625 m | Estimation |
| Réservoir | 120 L (≈ 88 kg à 0,735 kg/L), demi-plein par défaut (44 kg) | Constructeur |
| Boîte | séquentielle 6 rapports en transaxle (AMG) ; rapports 2,857 / 2,133 / 1,667 / 1,375 / 1,158 / 1,000, marche arrière 2,6, pont 3,4 (≈ 288 km/h au rupteur en 6e) | Type : constructeur ; rapports et pont : **estimations** |
| Pneus / jantes | 325/680-18 AV, 325/705-18 AR (rayon moyen retenu 0,346 m), jantes forgées 18" | Presse (carsales) |
| ABS / TC | ABS « multi-réglable » et antipatinage optimisé pour l'usure des pneus ; nombre de niveaux non publié | Constructeur ; 12 niveaux estimés |
| Freins | disques acier AV/AR, répartition ajustable ; couples 3 000 / 2 050 N·m par roue (59 % AV) | **Estimation** |
| Limiteur de stand | 60 km/h | Estimation (dépend du circuit) |

Sources : [Haupt Racing Team](https://hauptracingteam.de/en/mercedes-amg-gt3.html), [Mercedes-AMG Customer Racing](https://customerracing.mercedes-amg.com/en/vehicles/mercedes-amg-gt3.html) (page inaccessible en lecture automatique, consultée via les résultats de recherche), [carsales.com.au](https://www.carsales.com.au/editorial/details/mercedes-amg-gt3-racer-upgraded-119115), [lapmeta](https://www.lapmeta.com/pt/model/544) (≈ 1 300 kg, 2 050 mm, base communautaire). Rapports de boîte, voies, empattement et freins : aucune source trouvée, valeurs plausibles à confirmer par la fiche d'homologation SRO.

## Modèle GLB et nœuds

Source : export Sketchfab brut (179 nœuds anonymes, 57 maillages par matériau). `tools/content/blender/prepare_amg_gt3.py` (Blender 5.3, `blender --background --python ... -- <source.glb> <sortie.glb> [<sortie.blend>]`, utilise `tools/content/blender/islands.py`) supprime la chaîne de matrices Sketchfab, oriente le véhicule (avant `-Z`, haut `+Y`, `+X` à droite, conduite à gauche), sépare par îlots de triangles (sommets de même position regroupés, attributs conservés), regroupe et nomme les pièces, recopie l'attribution dans `asset.extras`. Le `.blend` de travail est hors Git (`artifacts/mercedes-amg-gt3/`). Textures intégrées (`gltf/embedded_image_handling=3` dans le `.glb.import`, comme la Porsche).

**Dimensions** (modèle avant normalisation, m) : largeur 2,0516 (pneus), hauteur 1,2421, longueur 4,6454. Cibles de `model.tscn` : **2,049 × 1,238** (Haupt Racing Team, fiche Mercedes-AMG GT3 : 4 746 × 2 049 × 1 238 mm, non spécifiée « Evo ») et longueur **4,645 = mesure du modèle** (estimation : le modèle est 2 % plus court que 4 746 mm, alors que largeur et hauteur concordent à 0,3 % ; facteur de normalisation ≈ 1, aucun avertissement `VehicleModelNormalizer`).

**Mesures après normalisation** (pour M3/M6) : empattement **2,630 m** (essieu avant z = −1,3506, arrière z = +1,2791) ; voie avant **1,719 m**, arrière **1,730 m** ; moyeux avant y = 0,340, arrière y = 0,356 ; rayon de pneu **0,340 m (avant) et 0,355 m (arrière)**, d'où `visual.importedWheelRadiusMeters` = 0,3475 (moyenne). Pneu : largeur 0,292 (avant) / 0,304 m (arrière), matériau opaque `StandardMaterial3D`.

| Nœud (sous `Asset`) | Contenu |
|---|---|
| `WheelFrontLeft/Right`, `WheelRearLeft/Right` | groupes de roue, origine au moyeu, axe de rotation parallèle à X ; chacun contient `Rim<Roue>` (jante, disque, écrous, logo de bouchon), `Tire<Roue>` (tore de 1 848 triangles, pneu seul) et `<Roue>Caliper` (étriers) |
| `Cockpit/SteeringWheel` | volant (24 968 triangles : couronne, boutons, étiquettes) ; couronne verticale (normale mesurée +Z Godot, sans inclinaison), `steering_wheel_group_path` |
| `Cockpit/Display` | écran du tableau de bord (138 triangles) |
| `Cockpit/Led_00…Led_09` | 10 LED de 22 triangles, de gauche à droite (X croissant) |
| `Cockpit/CenterMirror` | glace du rétroviseur central (44 triangles, matériau propre `MirrorGlass`) ; `Cockpit/CenterMirrorHousing` : boîtier (938 triangles, non déclaré comme miroir) |
| `Body/MirrorLeft`, `Body/MirrorRight` | glaces des rétroviseurs de portière (63 triangles, `MirrorGlass`, ex-`WorldGridMaterial`) ; les boîtiers restent dans la carrosserie |
| `Body/Windshield` | pare-brise (630 triangles) ; l'autocollant de pare-brise reste dans `Windows_Stickers` |
| `Body/WiperLeft`, `Body/WiperRight` | bras + balai (1 500 / 1 420 triangles), origine au pivot : gauche (−0,675 ; 0,734 ; −0,671), droite (0,236 ; 0,762 ; −0,706) en repère Godot normalisé |
| `Body/BrakeLamps` | feux stop (matériau `BrakeLamps` rouge émissif, 1 704 triangles : barres LED des feux arrière et troisième feu central) |
| `Cabin/Harness`, `Cabin/WindowNet` | sangles/filets côté milieu (1 662 triangles) et côté portière (1 774 triangles), voir réserves |
| `Body/Object_N` | le reste de la carrosserie et de l'habitacle, tel que livré |

Marqueurs de `model.tscn` (repère normalisé, estimés d'après la géométrie) : `DriverEye` (−0,40 ; 0,93 ; 0,55, d'après la tête d'appui), `SteeringWheel` (−0,398 ; 0,710 ; 0,206, centre de la couronne), `HeadlightLeft/Right` (±0,724 ; 0,575 ; −1,862), `BrakeLightLeft/Right` (−0,587 / 0,577 ; 0,70 ; 2,087, centre des barres LED), `Exhaust` (0 ; 0,28 ; 2,26, **estimation**, sorties sous le diffuseur). Marqueurs d'habitacle ajoutés par M4 : `Asset/Body/WiperPivot`, `Asset/Body/WiperPivot2`, `Asset/Body/WiperMotor`, `Asset/Keychain` (voir « Habitacle et visuels »).

Réserves : (1) Godot rend uniques les noms de nœuds de tout le GLB, d'où `Tire<Roue>` et `Rim<Roue>` au lieu de `Tire` ; chemins pour `visual.tireDeformation.tireMeshes` : `TireFrontLeft`, `TireFrontRight`, `TireRearLeft`, `TireRearRight` (relatifs au groupe de roue). (2) Le modèle ne contient pas de harnais distinct : `Cabin/Harness` regroupe les filets/sangles côté milieu (X > −0,5) et `Cabin/WindowNet` ceux côté portière (X < −0,5), tous deux faits de sangles croisées ; à confirmer visuellement en jeu par M4. (3) L'étrier arrière gauche est plus petit (2 962 triangles contre 3 652) dans le modèle source. (4) Feux de recul et clignotants : non distingués dans le modèle, laissés sur leurs matériaux d'origine. (5) Second écran (chrono) non identifié : M5 ajoute un quad dans `model.tscn` s'il le faut.

## Modèle et réglages RacingGame

`physics` est entièrement recalé sur l'AMG GT3 Evo (la copie provisoire de la Porsche est remplacée), à l'exception de `aerodynamics`, `aerodynamicDragKgPerMeter`, `chassisGroundProbes` et `chassisCollisionSpheres`, repris de la Porsche jusqu'à M6.

- **Masse** : 1 329 kg (1 205 à vide + pilote 80 + 44 de carburant), 48 % sur l'essieu avant, centre de gravité à x = −0,053 m. Composants `chassis` 860 kg, `engine` 255 kg (x = +0,78, moteur avant central), `gearbox` 90 kg (x = −1,05, transaxle), `fuel`, `driver`. Positions et inerties : **estimations** (répartition 48/52 retenue pour une GT3 à moteur avant ; inerties propres approximatives).
- **Pilote** : position estimée (x −0,35 ; y +0,33, conduite à gauche ; z 0,45), à recaler sur `DriverEye` quand M1 l'aura posé.
- **Moteur** : courbe de 360 N·m à 1 200 tr/min à 650 N·m à 4 800 tr/min (pic), 405 kW à 6 800–7 300 tr/min, 490 N·m au rupteur. Inertie 0,24 kg·m². Limiteur : souple 7 450, coupure 7 600, reprise 7 350 tr/min. Frein moteur 28 N·m au ralenti, 140 N·m au rupteur. Courbe reconstruite à partir des deux points constructeur : estimation.
- **Boîte** : séquentielle à crabots, dynamique de passage et embrayage de la Porsche (capacité d'embrayage portée à 1 000 N·m). Rapports et pont : estimations (voir plus haut).
- **Différentiel** arrière autobloquant : précharge 80 N·m, verrouillage 40 % en accélération, 25 % en décélération (estimation).
- **Direction** : rapport 13, braquage maximal 0,46 rad, chasse 0,14 rad, inclinaison du pivot 0,12 rad, déport 10 mm, Ackermann 0,35 (estimations ; relief de retour de force `cues` repris de la Porsche, déjà réglé pour le Moza R12). Réglage fin à faire en jeu.
- **Suspension** : ressorts à la roue AV / AR 92 / 98 kN/m (au combiné 203,7 / 211,9, voir « Suspension et cinématique »), barres anti-roulis 22 / 10 kN/m à la roue, débattement 95 mm (estimations, moteur avant donc ressort avant plus raide que la Porsche).
- **Aides** : ABS et TC repris de la Porsche (niveaux 12, défauts 8 et 6). `pitLimiter` 60 km/h, `fuel` 88 kg, consommation spécifique 285 g/kWh, `engineThermal` repris de la Porsche.
- **Surfaces** : profils de la Porsche (multiplicateurs de grip du composé). Les erreurs de schéma `surfaces/tarmac*` sont préexistantes (la Porsche les a aussi).

Scénarios M7 (catalogue dans `src/RacingGame.Physics.Headless/README.md`) : bandes de performance mesurées sur le solveur, 0-100 km/h 3,25 s (bande 3,0 à 3,8 s, ≈ 3,2 s en presse), 0-200 km/h 9,05 s (8,0 à 10,5 s), 200-0 km/h 85,7 m (70 à 105 m), vitesse atteinte 270 km/h (255 à 295 km/h), premier passage 87 km/h (70 à 110 km/h) : bandes larges, rapports, freins et courbe étant estimés. Le modulateur ABS à cycles de la Mercedes a une profondeur avant presque plate (0,35 / 0,30 / 0,35 aux niveaux 2 / 8 / 12) et un écart de fréquence 400/4 000 Hz de 23 % : à recaler avec les couples de frein sur télémétrie.

Contrôles : `--check-vehicle mercedes_amg_gt3` PASS. Aucun essai en roulage ni calage sur télémétrie : à faire (voir `docs/vehicle-calibration.md`).

## Habitacle et visuels

Bloc `visual` du `vehicle.json` (lot M4). Nœuds de `visual.nodes` : `Asset/Cabin/Harness`, `Asset/Cabin/WindowNet`, `Asset/Cockpit/CenterMirror`, `Asset/Body/Windshield`, `sideMirrors` = `Asset/Body/MirrorLeft|MirrorRight`. `rearCameraScreen` = `Asset/Body/Object_178` (petit écran incurvé du tableau de bord, 15 × 9 cm, sous le rétroviseur, matériau d'origine `WorldGridMaterial` : il affiche la caméra arrière, indépendamment du rétroviseur ; à valider en jeu). `centerMirrorMode` = `"mirror"`, décalage `centerMirrorYawDegrees/PitchDegrees` laissé à 0 (visée automatique depuis `DriverEye` ; capture contrôlée, à affiner en jeu).

- **Essuie-glaces** (`visual.wipers`, deux balais, un moteur) : `Body/WiperLeft` (pivot `WiperPivot`, x = −0,675) et `Body/WiperRight` (pivot `WiperPivot2`, x = 0,236), tandem (`phaseDeg` 0), moteur `WiperMotor` sous la baie entre les pivots (x = −0,22 ; y = 0,70 ; z = −0,70).
  - Repère de vitre des marqueurs mesuré sur le pare-brise du GLB (plan : normale +Y = (0 ; 0,855 ; −0,519), soit 31° sur l'horizontale ; +Z = haut de la vitre, +X = droite).
  - Axe de rotation de chaque bras (enfant `Axis` du marqueur de pivot) : la vitre est bombée (normale locale à 15° de la normale moyenne sur les bords) et les pivots sont au pied de la vitre, donc l'axe est calé pour que le balai reste sur le verre : gauche (−0,323 ; 0,685 ; −0,653), droite (0,068 ; 0,643 ; −0,763) en repère du modèle, soit 22° et 19° de la normale moyenne. Sur tout le balayage, l'écart médian du balai à la vitre reste à 13 mm de celui de la pose du modèle ; une extrémité du balai gauche s'enfonce de 19 mm au plus en fin de course (balai rigide sur une vitre à double courbure).
  - Le modèle est sculpté balais garés, bras horizontal vers la droite (bras à 9° (gauche) et 38° (droit) au-dessus de l'horizontale de la vitre, soit +81° / +52° du haut de la vitre) : `restAngleDeg` 0 (pose du modèle = parking), balayage vers le haut `sweepAngleDeg` −75 (gauche) et −55 (droit).
  - Calculé sur les sommets : le balai gauche reste dans x ∈ [−0,75 ; −0,10], hauteur de vitre ≤ 0,61 m (vitre : x ±0,77, 0,66 m)
  - le droit x ∈ [0,16 ; 0,75], hauteur ≤ 0,44 m
  - **les balais ne se croisent pas** (écart en x ≥ 0,32 m sur tout le balayage). `radiusMeters` 0,60 / 0,50 et `preloadNewtons` 10 : **estimations** (longueurs de bras 0,81 / 0,66 m)
  - cadences, moteur et frottement **repris de la Porsche**
  - amplitudes et phase à confirmer sur vidéo de l'AMG GT3 Evo (non faites). Écart au contrat : le marqueur n'est pas aligné sur le bras (+Z = haut de la vitre, comme la Porsche) car la physique ignore `restAngleDeg` et pose le bras garé le long de +Z : avec +Z le long du bras horizontal, la gravité latérale faisait dériver le balai à l'arrêt (27 mm, scénario `verify_wiper` en échec). La pose du bras étant lue sur le maillage, la zone essuyée sous la pluie part quand même du balai garé.
- **Son** (`audio.wipers`) : repris de la Porsche (timbre), à régler en jeu.
- **Peluche** (`visual.keychain`) : `props/capybara_plush.glb` copié de la Porsche ; marqueur `Keychain` (0 ; 1,014 ; −0,121), sous la face avant du boîtier du rétroviseur central (bornes du boîtier : y 1,014–1,105, z −0,121 à −0,059).
- **Éclairage d'habitacle** (`visual.cabinLighting`) : reprise de la Porsche (couleur, énergies), boîte 2,1 × 1,35 × 2,8 m centrée à (+0,4 ; −0,275 ; −0,055) de l'œil (le conducteur est à x = −0,40), calée sur l'emprise des pièces de `visual.nodes.cabin` (`Asset/Cockpit`, `Asset/Cabin`, `SteeringWheel` et les maillages de `Asset/Body` aux matériaux d'intérieur : sièges, console, châssis intérieur, arceau, pédalier).
- **Déformation des pneus** (`visual.tireDeformation.tireMeshes`) : `TireFrontLeft|FrontRight|RearLeft|RearRight` (noms effectifs de M1, relatifs au groupe de roue).
- **Code commun corrigé** : `VehicleHarness` et `VehicleWindowNet` ignoraient un nœud lui-même `MeshInstance3D` sans enfant (cas du GLB de la Mercedes) ; ils prennent désormais le nœud et ses descendants.
- **Contrôles** : `--check-vehicle mercedes_amg_gt3` PASS ; copies temporaires de `tools/godot/verify_wiper.gd`, `verify_tire_deformation.gd` et `verify_center_mirror.gd` visant la Mercedes : PASS ; capture intérieure (rétroviseur central, peluche, rétroviseurs de portière) vérifiée. Réserves : les balais sont masqués par la planche de bord en vue intérieure (vérification géométrique seulement) ; harnais et filet de vitre à confirmer en jeu (le GLB ne contient pas de harnais distinct, voir réserve 2).

## Aérodynamique

Aucune donnée publiée de traînée ni d'appui n'a été trouvée pour l'AMG GT3 Evo (recherche web : seulement des descriptions qualitatives des flics, du splitter et des tabliers de 2020). Tout ce qui suit est donc **estimé** ; les mesures de géométrie viennent du GLB.

- **Mesures GLB** (`tools/content/analyze_vehicle_aero.py ... --length 4.645 --wheelbase 2.63 --axle-midpoint 0.0358`, roues exclues par `Rim|Tire|Wheel(Front|Rear)` car le motif par défaut attrape `SteeringWheel`) : surface frontale 2,257 m², garde au sol de la caisse 68 mm, porte-à-faux avant 0,972 m / arrière 1,043 m, emprise X de −2,358 à +2,287 m.
- **Corps** : `areaM2` 2,257 (mesuré), Cx 0,295, soit le même produit SCx de caisse que la Porsche (0,666 m²) ; position (0,05 ; 0 ; 0,45) m, longueur de référence 2,63 m (empattement). Polaire de lacet, amortissements et refroidissement repris de la Porsche (estimation).
- **Carte aéro** : cellules de la Porsche, coefficients multipliés par 2,082 / 2,257 pour conserver les forces avec la nouvelle surface, balance avant relevée de +0,02 (moteur avant, 48 % de masse avant) ; hauteurs de référence 70 / 103 mm (garde mesurée 68 mm à l'avant). Modificateurs de décrochage et de flexion repris de la Porsche.
- **`aerodynamicDragKgPerMeter`** 0,64 kg/m (loi sans bloc aéro, ½ ρ SCx avec SCx ≈ 1,04 m²).
- **Cohérence** (`--calibrate mercedes_amg_gt3`) : SCx 1,04 / 1,03 / 1,02 m² et SCz 2,08 / 2,04 / 1,96 m² à 150 / 200 / 250 km/h, balance avant 45 %. Bilan de puissance à 288 km/h (80 m/s, ≈ 7 480 tr/min, rupteur) : traînée ≈ 323 kW + roulement ≈ 18 kW pour ≈ 360 kW disponibles aux roues, la vitesse de pointe est donc limitée par le rupteur de 6e, comme prévu en M3. Le « vmax » de la calibration (270 km/h) est une valeur en fin de fenêtre d'accélération, pas l'équilibre.
- **Sondes de caisse** : 105 points (`tools/content/generate_chassis_probes.py`, mêmes réglages, `--max-points 128`, pas 0,39 m dessous / 0,73 m dessus), fond plat à 70 mm, nez 110 mm, diffuseur 150–180 mm. 12 sphères de collision d'après l'emprise : nez (2,07), coins avant (1,95 ; ±0,72), coins arrière (−2,07 ; ±0,55), flancs (±0,45 ; ±0,75), fond plat, deux sphères de toit (1,21 et 1,17 m).
- **Contrôles** : scénarios « sondes de caisse au repos » (aucun appui après affaissement, 105 sondes) et « virage à grand rayon avec appui aéro (Mercedes-AMG GT3) » : pic 2,01 g à 145 km/h, sans comportement aberrant (la sortie de piste du balayage est le comportement normal du scénario à vitesse croissante, comme pour la Porsche). Calage sur télémétrie : à faire.

## Écran du tableau de bord et réglages du cockpit

**Réglages du cockpit (M3)** : ABS 12 niveaux (défaut 8) et antipatinage 12 niveaux (défaut 6), échelles de glissement 1,8 à 0,6 et de vitesse 0,5 à 1,5, comme la Porsche (le nombre de niveaux de l'AMG n'est pas publié : estimation). Répartition de freinage −6 à +6 points par pas de 0,5. Cartographie de pédale : 10 niveaux, défaut 0. Cartographies moteur : `RACE` (neutre), `SAVE` (couple 0,90, débit 0,88, pédale adoucie 1,1), `WET` (couple 0,85, exposant 1,35, débit 0,90), toutes estimées. L'écran du tableau de bord est rempli par M5.

**Écran (M5).** `dashboardDisplay` : nœud `Asset/Cockpit/Display` (matériau `MI_Mercedes_AMG_GT3_Evo_Cockpit_Screen`, 138 triangles, plan face au pilote), image 1 024 × 776, gabarit `amg` (imitation de l’écran Bosch de l'AMG GT3 Evo, voir `vehicles/README.md`, « Écran du tableau de bord »), pages `drive`, `tyres`, `timing`, première page `drive`.

- UV mesurées sur le maillage : U de 0,0217 à 0,9839, V de 0,1016 à 0,8303, d'où `uvOrigin` [0,0217 ; 0,8303] et `uvSize` [0,9622 ; −0,7287] (V inversé : V croît avec Y, l'image se lit de haut en bas).
- Rapport 0,9622 / 0,7287 = 1,32, celui de la géométrie (0,118 × 0,089 m), donc l'image 1 024 × 776 n'est pas déformée.
- Le contenu exact des pages de l'unité réelle n'étant pas publié, la disposition est une imitation (estimation) : bandeau ABS, TC, MAP, BB, rapport et vitesse, tour et écart, eau/huile, carburant.
- ABS, TC, réserve de carburant et alarme moteur, sans LED sur ce modèle, s'affichent à l'écran.

**Chrono (M5).** Le modèle n'a pas de second écran : `model.tscn` ajoute un quad `Asset/Cockpit/LapTimer` (0,08 × 0,0203 m, soit le rapport 512 × 130 du gabarit `lapTimer`, à (−0,285 ; 0,77 ; −0,157), juste à droite de l'écran et 1 mm devant son plan). `lapTimerDisplay` : UV pleines (0 à 1, quad de Godot, sans transposition). Position et taille sont une estimation à confirmer en jeu.

## LED du tableau de bord

`dashboardLights` : 10 LED `Asset/Cockpit/Led_00…Led_09` (22 triangles chacune, matériau `Interactive_Lights` partagé, dupliqué par LED à l'exécution), de gauche à droite, test de démarrage de 0,9 s.

- Barre de régime (`segmentBar`) relative à `upshiftRpm` : seuils −1 900, −1 600, −1 300, −1 050, −820, −620, −440, −280, −140 et −40 tr/min (hystérésis 75), soit la première LED à environ 5 550 tr/min avec le point de passage de 7 450 tr/min mesuré en 1re (M3 : moteur M159, rupteur 7 600 tr/min, ralenti 1 200 tr/min) et les dix LED allumées au point de passage.
- Couleurs : 4 vertes, 4 rouges, 2 bleues (estimation : les couleurs et les seuils exacts de la voiture ne sont pas publiés).
- Au point de passage et au limiteur, la barre clignote à 8 Hz.
- Le modèle ne contient pas d'autres LED : les voyants ABS, TC, limiteur de stand, réserve de carburant et alarme moteur sont montrés par l'écran (gabarit `amg`), non par des LED.
- Scénario Headless « tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3 »
- contrôle Godot par un aperçu temporaire des scripts `tools/godot/verify_dashboard_*.gd` (M7 les généralisera).

## Direction et retour de force

Principe et chasse, pivot, déport, Ackermann (issus de la cinématique) : voir la section [Direction et retour de force](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#direction-et-retour-de-force) de la GT3 R.

| Réglage | Valeur | Source ou estimation |
|---|---|---|
| Rapport de direction (`steeringRatio`) | 13 | estimation |
| Inertie ramenée au volant (`steering.system.inertiaKgM2`) | 0,02 kg·m² | estimation, aucune source Mercedes : valeur de la Porsche 992 GT3 R (deux roues et fusées autour du pivot ÷ 13², même rapport de direction 13 et même classe de masse) |
| Frottement de crémaillère (`steering.system.frictionNm`) | 0,5 N·m au volant | estimation, aucune source Mercedes : valeur de la Porsche 992 GT3 R (crémaillère à assistance de GT3, 0,3 à 0,8 N·m) |
| Amortissement (`steering.system.dampingNmsPerRad`) | 0,7 N·m·s/rad | estimation, aucune source Mercedes : valeur de la Porsche 992 GT3 R, retenue pour la stabilité du volant lâché. Sans bloc, le couple de colonne était envoyé seul, sans amortissement : le volant lâché oscillait à l'arrêt (75 à 178 mrad crête à crête au banc de boucle fermée). Contrôle de stabilité à vitesse : scénario « volant lâché à l'arrêt » (boucle fermée) |
| Butée de crémaillère (`rackStopRampRadians`, `rackStopDampingNmsPerRad`) | 0,06 rad, 2 N·m·s/rad | défauts du bloc |

Essais restants : réglage fin sur le Moza R12 V2 en jeu (sous-virage, contre-braquage, ABS, vibreurs, volant lâché).

## Suspension et cinématique

Cinématique de double triangle, repère et convention : voir la section [Suspension et cinématique](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#suspension-et-cinématique) de la GT3 R. Les cotes ci-dessous sont des estimations.

- **Train** : double triangle aux deux essieux (hypothèse non sourcée : la base AMG GT est réputée à doubles triangles AV/AR). À confirmer par la fiche d'homologation ou le manuel du constructeur.
- **Cotes utilisées** : empattement 2,63 m, voies 1,665 / 1,625 m (estimations de la fiche) ; rayon de roue 0,346 m ; centre de roue à Y 0,8325 m (avant) et 0,8125 m (arrière).
- **Estimées** : triangle inférieur à 0,145 à 0,16 m du sol, supérieur à 0,50 à 0,52 m ; ancrages au châssis et biellette de direction aux mêmes cotes que la GT3 R ; course de crémaillère 8,9 mm/rad de volant (butée 49 mm) ; combiné et biellette de barre à peu près verticaux. Les ancrages sont posés pour retrouver l'ancienne géométrie : chasse 0,14 rad, inclinaison de pivot 0,12 rad, déport 10 mm, carrossage et pincement statiques nuls, Ackermann d'environ 0,35 (émergent).
- **Raideurs recalées** (au combiné, rapport de levier appliqué), pour garder à la roue les valeurs d'avant le plan : ressort 92 / 98 kN/m, barres 22 / 10 kN/m, amortisseur 6,5 kN·s/m. Combiné ressort 203,7 / 211,9 kN/m, amortisseur 14,4 / 14,1 kN·s/m, barre 31,0 / 14,1 kN/m. Le scénario « cinématique des véhicules » borne les écarts à la voiture à roue coulissante ; ses équivalents Porsche et Mercedes tournent à l'identique.
- Essais restants : voir la GT3 R.

## Masses non suspendues et pneus

Masse et répartition statique à l'avant : 1 329 kg / 48 % (1 205 kg à vide + pilote 80 kg + demi-plein 44 kg), estimée. Masse non suspendue par roue AV / AR : 38 / 41 kg (estimation, jantes forgées 18"). Raideur radiale par pneu AV / AR : 280 / 290 kN/m, amortissement radial 1 300 / 1 400 N·m·s⁻¹ (repris de la Porsche, à peine ajustés). Pneus 325/680-18 AV et 325/705-18 AR : rayon retenu 0,346 m pour les deux essieux (680 mm donne 0,340 m, 705 mm donne 0,3525 m), largeur 0,325 m, charge nominale 3 300 / 3 600 N, masse de pneu 13,5 / 14,5 kg. Composé, modèle thermique, usure et plats de pneu (4,5 mm/MJ, 3 mm) repris de la Porsche : **estimations**, sans donnée du manufacturier.

Composés (`physics.tires.compounds`) : `slick` et `wet`, valeurs de la GT3 R reprises par analogie ([Masses non suspendues et pneus](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#masses-non-suspendues-et-pneus)). Sur l'appui de 120 s du scénario `pneus pluie`, le slick de l'AMG sort de sa fenêtre par le haut : le test thermique ne porte que sur la Porsche.

## Ralenti

`engine.idleCombustionFluctuation` : 4 événements par tour (V8 : quatre allumages par tour de vilebrequin), amplitude périodique 0,09, variabilité de cycle 0,03. Ralenti à 1 200 tr/min, calage à 600 tr/min. Estimations (V8 de 6,2 L à gros volant, moins lobulé que le flat-six de la Porsche), à affiner par télémétrie.

## Audio

**Provenance.** Banque `audio/rss_gtm_mercer_v8.bank` (170 Mo, FMOD Studio, même format 80/70 que la Porsche), versionnée via Git LFS (`.gitattributes`, décision D2). Les dossiers `sound/Mercedes AMG GT3/` ne sont pas suivis par Git ; seul le `.bank` du paquet est utilisé. Les `Master.bank` (43,8 Mo) et `Master.strings.bank` (128 Ko) sont des copies identiques (octet à octet) de celles de la Porsche, dont les 29 GUID de bus, VCA et instantanés sont communs (d'après le plan, non relus ici).

**Inventaire** (`tools/fmod_bank_inspect --instances`, sortie dans `artifacts/mercedes-amg-gt3/bank_inventory.json`) : 19 événements, les 11 rôles de `studioEvents` se chargent et créent une instance (0 erreur). Bornes relevées : `rpms` 0–20000 (`engineExt`), `rpms` 0–15000 (`engineInt`), `drivetrain_speed` 0–350 (`transmission`), `speed` 0–500 (`wind`), identiques aux défauts. Aucun `studioParameters` n'est donc déclaré ; les noms de paramètres sont ceux par défaut.

**Bloc `audio`.** `bank`, `studioMasterBanks` (strings puis Master), `studioEvents` (GUID de GUIDs.txt, table de M2). `studioCabinVibrationGain` 6 et `cabinVibration` sont repris de la Porsche, **estimation non mesurée sur la Mercedes, à régler en jeu** (le V8 et la masse diffèrent). Les réglages communs (`minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`) ne sont pas déclarés : ce sont les défauts documentés, comme pour la Porsche. Crissement : bloc `squeal` de chaque composé (slick 1,15 à 2,5 de saturation, pluie 0,9 à 2,0), **estimation à régler à l'écoute** ; modèle dans [Crissement des pneus](../../../src/RacingGame.Audio/README.md#crissement-des-pneus). Le bloc `audio.wipers` est ajouté par M4.

**Pas de turbo.** Le V8 atmosphérique n'a pas d'événement `turbo` ni de `physics.engine.turbo` ; les événements `tractioncontrol_*`, `gear_grind`, `horn`, `door`, `wheel` et `bodywork` ne sont pas branchés, comme pour la Porsche.

**Vérification.** `RacingGame.Physics.Headless` : le scénario `StudioAudioScenarios` vérifie désormais, pour chaque package qui déclare une banque, les deux Master banks, les 11 rôles et un fichier réel (pas un pointeur Git LFS non tiré). Essais restants en jeu : niveau du moteur et des vibrations, crissement, et vérification de la lecture réelle dans Godot (`tools/godot/verify_*` non exécutés ici).

## Calibrage réel (sec)

Bandes D1 à D10, M1 de `docs/calibration-references.md`, mesurées par `--calibrate-real mercedes_amg_gt3 --group dry` (M1 : `--group qss`). Départ : D1 1,85 g, D6 0,254 °/g et D8 0,093 s hors bande, M1 97,3 s hors bande.

| Levier | Avant -> après | Bandes touchées | Mesure avant -> après |
|---|---|---|---|
| `rearModel.nominalLoadNewtons` (équilibre) | 3600 -> 4150 N | D6, D7 | D6 0,254 -> 0,308 ; D7 0,319 -> 0,376 |
| `massComponents[chassis].inertiaKgM2` z (transitoire) | 1150 -> 1350 kg·m², masse totale inchangée | D8, D10 | D8 0,093 -> 0,106 s ; D10 0,062 -> 0,071 s |
| slick `tarmacDry` `lateralGrip` | 2,2 -> 2,0 | D1, D2, D6, M1 | D1 1,85 -> 1,68 g ; D2 1,92 -> 1,75 g ; D6 0,308 -> 0,318 ; M1 97,3 -> 99,3 s |
| pneu pluie `tarmacDry` `lateralGrip` | 1,76 -> 1,6 | aucune (rapport pluie/slick 0,8 conservé) | scénario « pneus pluie » |

Résultat : D1 à D10 et M1 dans leurs bandes (D4 1,70 g et D6 0,318 près de la borne). Le grip latéral du pneu pluie suit celui du slick, car « pneus pluie » exige un rapport de 0,80 (sec) et 1,4 (mouillé). Effet de bord : W3 lat 0,377 -> 0,372 (reste hors bande, à reprendre au prompt 08, bandes W non traitées ici).

## Calibrage réel (mouillé)

Mêmes valeurs que la GT3 R (classe GT3, sans source propre au manufacturier), `WetnessReferenceMeters` 0,28 mm. Mesure : `--calibrate-real mercedes_amg_gt3 --group wet` (W12, W13 : `--group qss`). Départ (H0 0,15 mm) : W3 lat, W4, W6 lat, W8 à W10, W16 hors bande.

| Levier | Avant -> après | Bandes touchées | Mesure avant -> après |
|---|---|---|---|
| slick `tarmacWet` multiplicateurs long / lat | 0,378 / 0,309 -> 0,30 / 0,31 | W1, W3, W5 | W1 0,77 / 0,73 -> 0,87 / 0,81 ; W3 lat 0,377 -> 0,49 ; W5 0,35 / 0,39 -> 0,39 / 0,34 |
| pluie `tarmacWet` multiplicateur lat | 0,541 -> 0,56 | W2, W4, W6, W7 | W4 lat 0,50 -> 0,56 ; W6 lat 0,49 -> 0,51 |
| pluie `evacuationMm` | 1,5 -> 0,4 | W8, W10 | W8 1,13 -> 0,87 ; W10 0,33 -> 0,39 ; W9 0,33 |

Restent hors : W9 0,325 et W10 0,388 (bloquantes, même cause que la GT3 R : la loi d'aquaplanage était saturée dès 0,3 mm ; depuis le plan 30, elle est graduée par l'épaisseur avec `FullLiftDepthMeters` = 1,9 mm, valeur estimée à la main et non recalée sur les bandes W8 à W10, à mesurer sur main) ; W4 lat 0,559 et W6 lat 0,508 (estimées, le grip latéral mouillé de la Mercedes reste sous celui de la GT3 R : 0,60 et 0,55 demanderaient un multiplicateur propre à la voiture, sans source) ; W12 0,425 et W13 0,797 (estimées, validation). W16 0,89, M1 99,3 s et D1 à D10 inchangés.

## Sources des valeurs

Recherche web du 2026-12-01. Cibles dans `targets/mercedes_amg_gt3.json` ; seule E6 est `sourced`, le reste reste `estimate`.

| Grandeur | Réel (source) | Manifeste |
|---|---|---|
| Masse | moins de 1 285 kg selon BoP (homologation FIA), 1 285 kg en base (24h Series ; more-cars.net) | E6 ; manifeste non modifié |
| Puissance | 550 ch (404,5 kW), 650 N·m, V8 6 208 cm³ (more-cars.net, lapmeta) | non modifié |
| Réservoir | 120 L (more-cars.net) | non modifié |
| Pneus | 325/680-18 avant, 325/705-18 arrière (24h Series) | non modifié |
| Freins | disques 390 mm avant, 355 mm arrière (24h Series) | non modifié (couples estimés) |
| 0-100 km/h | 3 s dans une base de données (more-cars.net), valeur constructeur non retrouvée | E1 reste `estimate` |
| ABS, antipatinage | présents (ABS à logiciel réglable cité par 24h Series) ; niveaux réglables et réglage autorisé en course non publiés | rien supposé de plus |
| Imola, GTWC Europe Endurance 2020 | pole Audi 1:41.213 ; AMG #88 troisième ; Marciello à 0,017 s du meilleur temps de Q1 (racecar.com) | M1 reste `estimate` (aucun temps AMG publié) |

Introuvables : empattement, voies, répartition des masses, rapports et pont, régime maxi, appui et traînée, pointe, 0-200, décélération et accélération latérale, 200-0, vitesses de virage à Imola.

Sources consultées : [24h Series, Inside the 2020 Mercedes-AMG GT3 Evo](https://www.24hseries.com/news/inside-the-2020-mercedes-amg-gt3-andlsquo-evo-stefan-wendl) ; [more-cars.net](https://more-cars.net/mercedes-amg-gt3-evo__92151) ; [racecar.com, GTWC Imola 2020](https://www.racecar.com/News/92539/motorsport/attempto-racing-audi-on-pole-for-gt-world-challenge-europe). La page Mercedes-AMG Customer Racing renvoie 403.

## Attribution du modèle

« Mercedes AMG GT3 Evo 2020 | www.vecarz.com » par **vecarz** (https://sketchfab.com/heynic), licence **CC BY 4.0** (http://creativecommons.org/licenses/by/4.0/), source : https://sketchfab.com/3d-models/mercedes-amg-gt3-evo-2020-wwwvecarzcom-39e77243109f4e5cb7134b6f31c8f619. Modifications : réorientation, séparation et renommage des pièces, matériaux `BrakeLamps` et `MirrorGlass`, par `tools/content/blender/prepare_amg_gt3.py`. L'attribution est aussi dans `asset.extras` du GLB.

## Masse, ligne droite, pneu sec

Mesures `--calibrate mercedes_amg_gt3` et `--limit mercedes_amg_gt3`. Départ : E6 1329 kg hors [1246-1323] ; E1-E5 dans leur bande (0-100 3,23 s, 0-200 9,02 s, pointe 271 km/h), aucun réglage de moteur, boîte, différentiels ni traînée nécessaire ; L2 0,844, L3 0,344, L6 0,150 et L10 149° hors bande. Pneu : slick GT3 de même catégorie que la GT3 R, forme validée de celle-ci reprise ; `nominalLoadNewtons` par essieu (3300 / 4150 N, rapport 1,26 pour les Michelin 600 / 730 daN) conservé, charges statiques par pneu AV / AR 3100 / 3360 N avec 48 % à l'avant.

| Levier | Avant → après | Cible : mesure avant → après | Source ou calcul |
|---|---|---|---|
| `massComponents[chassis].massKg` (étape 1) | 860 → 850 | E6 1329 → 1319 kg | BoP « moins de 1285 kg » pilote compris : 1205 kg à vide estimé, fluides et carrosserie à ±10 kg |
| `compound.front.lateralSlidingGripFraction` (étape 3) | 0,72 → 0,80 | L2 0,844 → 0,889 | un slick GT garde 85 à 95 % de son effort latéral à 2·α_pic (Pacejka, chap. 3) |
| `compound.front.tractionSlip.peakSlipRatio` (étape 3) | 0,15 → 0,13 | L6 0,150 → 0,130 ; L7 0,887 → 0,897 | pic longitudinal d'un slick de course à 8-13 % |
| `compound.front.pneumaticTrail.decayExponent` (étape 3) | 2,0 → 3,0 | L3 0,344 → 0,406 | valeur de la GT3 R, plage 2-4 |

Résultat : E1-E6 et L1-L9, L11, L12 dans leur bande, D1 1,67 g, D2 1,74 g (étape 4 : aucun réglage de grip ni d'appui). Restent : L10 147° (cible contestée, voir journal du plan) et D4 1,70 g au bord de la bande (étape 6). Aucune fiche de pneu pour l'AMG. `SolverRevision` 4 → 5.


## Châssis, freinage, aides

Mesures `--calibrate`, `CAL_BALANCE=1`, `CAL_TRAIL=1`, `CAL_TRAIL_CLOSED=1`. Étape 5 : D6-D10 et L8-L12 déjà dans leur bande (hors L10, contestée) ; sous-virage à R80, R160 et R300 (dérive avant 1,8 à 5,2° contre arrière 1,5 à 3,3°, pic arrière 3,6° au plus à 1,65 g), moteur avant stable, aucune retouche de suspension, différentiel, direction ni inertie. Étape 7 : ABS 200-0 91,2 m contre 107,3 m sans (blocage 0,00 s contre 3,25 s) ; antipatinage sur mouillé 30-100 km/h 7,61 s contre 10,87 s sans ; réglages inchangés.

| Levier | Avant → après | Cible : mesure avant → après | Source ou calcul |
|---|---|---|---|
| `frontBrakeTorqueNm` / `rearBrakeTorqueNm` (étape 6, par roue) | 3000 / 2050 → 3300 / 1900 (59 % → 63 % de couple AV ; 64,5 % de force AV avec rayons 0,340 / 0,355 m) | D4 1,70 → 1,68 g [1,35-1,70] ; D3 1,92 g ; D5 90,2 → 89,1 m ; freinage en appui (1,33 g, frein 0,3) dérive AR 6,7 → 6,0° | charges dynamiques à 1,7 g : 48 % statique + a·h/L (h 0,436 m, L 2,63 m) donne 76 % idéal ; les GT3 réelles freinent à 58-65 % AV, sous l'idéal, pour garder l'arrière stable avec l'ABS ; 63 % retenu |

## Limites connues

Cibles de `src/RacingGame.Physics.Headless/targets/mercedes_amg_gt3.json` (plan 31, `docs/calibration-references.md`) : 58 cibles, 6 bloquantes (`sourced`), 52 restées `estimate` (dont M1, D1-D10, W1-W7, W12-W14, W16, E1-E5, T1-T10, F1-F3, L1-L12 : aucune cible du banc de limite n'est `validated`).

- L10 (angle de volant à 2·α_pic, [10-60] °) : 147 °, hors bande, cible contestée (même cause que la GT3 R) ; aucune source ne corrige la bande.
- F1 (couple de colonne à 1 g, R 80 m) : 39,6 N·m contre [5-25] : aucune assistance de direction dans le manifeste ni le solveur.
- Freinage : répartition de couple de 3300 / 1900 N·m par roue (63 % à l'avant) calée sur D4 (1,68 g, bande [1,35-1,70], au bord) ; frein, rapports, voies et courbe moteur du mod restent des estimations.
- Masse : 850 kg de châssis (1319 kg en ordre de course) d'après la BoP « moins de 1285 kg » ; la source donne un maximum.
- Tour lancé du pilote à Imola : 2:28,552, soit 49,2 % au-dessus du QSS (M1 dans la bande) ; écart du pilote, pas de la voiture. T10 non mesurable, A1-A4 sans cible.
- Pas d'essai en jeu de l'AMG à ce stade (à confirmer).

