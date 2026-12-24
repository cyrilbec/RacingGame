# Mercedes-AMG GT3 Evo — Spécifications

## Références constructeur

Configuration de référence : Mercedes-AMG GT3 Evo (2020 et après), hors BoP, moteur M159 6,2 L à son niveau d'homologation « plein » (550 ch, 650 N·m).

| Donnée | Valeur | Statut |
|---|---|---|
| Moteur | V8 6,2 L atmosphérique M159, carter sec (cylindrée 6 208 cm³) | Constructeur ; la page Haupt Racing donne 6,3 L pour la GT3 d'origine |
| Puissance / couple | ≈ 550 ch (405 kW) à 7 300 tr/min ; ≈ 650 N·m à 4 800 tr/min, selon BoP | Constructeur (via Haupt Racing) |
| Régime maximal | 7 600 tr/min (coupure), ralenti 1 200 | Estimation |
| Masse | 1 285 kg à vide, sans pilote ni essence ni lest de BoP | [FIA, annexe J, art. 257A, 201](https://www.fia.com/sites/default/files/257a_2024.pdf) ; [tableau de BoP SRO du 26/04/2025](https://www.gt-world-challenge-america.com/documents/notice/1438/f8ff82bd4e7af413592def5ffa0eb6.pdf) ; répartition entre composants estimée |
| Dimensions | 4 746 × 2 049 × 1 238 mm | Constructeur (via Haupt Racing) |
| Empattement | 2,63 m (base AMG GT ; l'Evo peut différer) | Estimation |
| Voies AV / AR | 1,665 / 1,625 m | Estimation |
| Réservoir | 120 L (≈ 88 kg à 0,735 kg/L), demi-plein par défaut (44 kg) | Constructeur |
| Boîte | séquentielle 6 rapports en transaxle (AMG) ; rapports 2,857 / 2,133 / 1,667 / 1,375 / 1,158 / 1,000, marche arrière 2,6, pont 3,4 (≈ 288 km/h au rupteur en 6e) | Type : constructeur ; rapports et pont : **estimations** |
| Pneus / jantes | 325/680-18 AV, 325/705-18 AR (rayon moyen retenu 0,346 m), jantes forgées 18" | Presse (carsales) |
| ABS / TC | ABS « multi-réglable » et antipatinage optimisé pour l'usure des pneus ; nombre de niveaux non publié | Constructeur ; 12 niveaux estimés |
| Freins | disques acier AV/AR de 390 / 355 mm, répartition ajustable ; couples 3 300 / 1 900 N·m par roue (63 % AV) | Disques : 24h Series ; couples **estimés** |
| Limiteur de stand | 60 km/h | Estimation (dépend du circuit) |

Sources : [Haupt Racing Team](https://hauptracingteam.de/en/mercedes-amg-gt3.html), [Mercedes-AMG Customer Racing](https://customerracing.mercedes-amg.com/en/vehicles/mercedes-amg-gt3.html) (page inaccessible en lecture automatique, consultée via les résultats de recherche), [carsales.com.au](https://www.carsales.com.au/editorial/details/mercedes-amg-gt3-racer-upgraded-119115), [lapmeta](https://www.lapmeta.com/pt/model/544) (≈ 1 300 kg, 2 050 mm, base communautaire). Rapports de boîte, voies, empattement et freins : aucune source trouvée, valeurs plausibles à confirmer par la fiche d'homologation SRO.

## Modèle GLB et nœuds

Source : export Sketchfab brut (179 nœuds anonymes, 57 maillages par matériau). `tools/content/blender/prepare_amg_gt3.py` (Blender 5.3, `blender --background --python ... -- <source.glb> <sortie.glb> [<sortie.blend>]`, utilise `tools/content/blender/islands.py`) supprime la chaîne de matrices Sketchfab, oriente le véhicule (avant `-Z`, haut `+Y`, `+X` à droite, conduite à gauche), sépare par îlots de triangles (sommets de même position regroupés, attributs conservés), regroupe et nomme les pièces, recopie l'attribution dans `asset.extras`. Le `.blend` de travail est hors Git (`artifacts/mercedes-amg-gt3/`). Textures intégrées (`gltf/embedded_image_handling=3` dans le `.glb.import`, comme la Porsche).

**Dimensions** (modèle avant normalisation, m) : largeur 2,0516 (pneus), hauteur 1,2421, longueur 4,6454. Cibles de `model.tscn` : **2,049 × 1,238** (Haupt Racing Team, fiche Mercedes-AMG GT3 : 4 746 × 2 049 × 1 238 mm, non spécifiée « Evo ») et longueur **4,645 = mesure du modèle** (estimation : le modèle est 2 % plus court que 4 746 mm, alors que largeur et hauteur concordent à 0,3 % ; facteur de normalisation ≈ 1, aucun avertissement `VehicleModelNormalizer`).

**Mesures après normalisation** : empattement **2,630 m** (essieu avant z = −1,3506, arrière z = +1,2791) ; voie avant **1,719 m**, arrière **1,730 m** ; moyeux avant y = 0,340, arrière y = 0,356 ; rayon de pneu **0,340 m (avant) et 0,355 m (arrière)**, d'où `visual.importedWheelRadiusMeters` = 0,3475 (moyenne). Pneu : largeur 0,292 (avant) / 0,304 m (arrière), matériau opaque `StandardMaterial3D`.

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

Marqueurs de `model.tscn` (repère normalisé, estimés d'après la géométrie) : `DriverEye` (−0,40 ; 0,93 ; 0,55, d'après la tête d'appui), `SteeringWheel` (−0,398 ; 0,710 ; 0,206, centre de la couronne), `HeadlightLeft/Right` (±0,724 ; 0,575 ; −1,862), `BrakeLightLeft/Right` (−0,587 / 0,577 ; 0,70 ; 2,087, centre des barres LED), `Exhaust` (0 ; 0,28 ; 2,26, **estimation**, sorties sous le diffuseur). Marqueurs d'habitacle : `Asset/Body/WiperPivot`, `Asset/Body/WiperPivot2`, `Asset/Body/WiperMotor`, `Asset/Keychain` (voir « Habitacle et visuels »).

Réserves : (1) Godot rend uniques les noms de nœuds de tout le GLB, d'où `Tire<Roue>` et `Rim<Roue>` au lieu de `Tire` ; chemins pour `visual.tireDeformation.tireMeshes` : `TireFrontLeft`, `TireFrontRight`, `TireRearLeft`, `TireRearRight` (relatifs au groupe de roue). (2) Le modèle ne contient pas de harnais distinct : `Cabin/Harness` regroupe les filets/sangles côté milieu (X > −0,5) et `Cabin/WindowNet` ceux côté portière (X < −0,5), tous deux faits de sangles croisées ; à confirmer visuellement en jeu. (3) L'étrier arrière gauche est plus petit (2 962 triangles contre 3 652) dans le modèle source. (4) Feux de recul et clignotants : non distingués dans le modèle, laissés sur leurs matériaux d'origine. (5) Second écran (chrono) absent du modèle : `model.tscn` ajoute le quad `Asset/Cockpit/LapTimer` (voir « Écran du tableau de bord et réglages du cockpit »).

## Modèle et réglages RacingGame

`physics` est recalé sur l'AMG GT3 Evo. L'aérodynamique (carte, polaire de lacet, refroidissement) dérive de celle de la GT3 R mise à l'échelle (voir « Aérodynamique »).

- **Masse** : 1 409 kg (1 285 kg à vide + pilote 80 + 44 de carburant), 48 % sur l'essieu avant, centre de gravité à x = −0,052 m. Composants `chassis` 940 kg (x = −0,1215 ; inertie [364,9 ; 1 105,9 ; 1 492,9] kg·m²), `engine` 255 kg (x = +0,78, moteur avant central), `gearbox` 90 kg (x = −1,05, transaxle), `fuel` 44 kg (x = −0,95), `driver` 80 kg. Positions et inerties : **estimations** (répartition 48/52 retenue pour une GT3 à moteur avant ; inerties propres approximatives).
- **Pilote** : position estimée (x −0,35 ; y +0,33, conduite à gauche ; z 0,45), à recaler sur `DriverEye`.
- **Moteur** : courbe de 360 N·m à 1 200 tr/min à 650 N·m à 4 800 tr/min (pic), 405 kW à 6 800–7 300 tr/min, 490 N·m au rupteur. Inertie 0,24 kg·m². Limiteur : souple 7 450, coupure 7 600, reprise 7 350 tr/min. Frein moteur 28 N·m au ralenti, 140 N·m au rupteur. Courbe reconstruite à partir des deux points constructeur : estimation.
- **Boîte** : séquentielle à crabots, dynamique de passage et embrayage de la Porsche (capacité d'embrayage 1 000 N·m). Rapports et pont : estimations (voir plus haut).
- **Différentiel** arrière autobloquant à rampes (`rampLsd`) : précharge 160 N·m, rampes de 81° en accélération et 84,5° en décélération (estimation).
- **Direction** : rapport 13, braquage maximal 0,46 rad ; chasse 0,14 rad, inclinaison du pivot 0,12 rad, déport 10 mm et Ackermann 0,35 viennent de la cinématique (estimations). Réglage fin à faire en jeu.
- **Suspension** : ressorts à la roue AV / AR 92 / 98 kN/m (au combiné 203,7 / 211,9, voir « Suspension et cinématique »), barres anti-roulis 22 / 10 kN/m à la roue, débattement 95 mm (estimations, moteur avant donc ressort avant plus raide que la Porsche).
- **Aides** : ABS et TC repris de la Porsche (niveaux 12, défauts 8 et 6). `pitLimiter` 60 km/h, `fuel` 88 kg (consommation spécifique 285 g/kWh, débit au ralenti 0,5 g/s, réserve 10 L), `engineThermal` repris de la Porsche.
- **Surfaces** : profils de la Porsche (multiplicateurs de grip du composé).

Bandes de performance de `targets/mercedes_amg_gt3.json` (`estimate` : rapports, freins et courbe estimés) : 0-100 km/h [3,0 ; 3,8] s (≈ 3,2 s en presse), 0-200 km/h [8,0 ; 10,5] s, 200-0 km/h [82 ; 95] m, pointe [255 ; 295] km/h ; mesures dans « Masse, ligne droite, pneu sec » et « Châssis, freinage, aides ». Le modulateur ABS à cycles a une profondeur avant presque plate (0,35 / 0,30 / 0,35 aux niveaux 2 / 8 / 12) et un écart de fréquence 400/4 000 Hz de 23 % : à recaler avec les couples de frein sur télémétrie.

Contrôles : `--check-vehicle mercedes_amg_gt3` PASS. Aucun essai en roulage ni calage sur télémétrie : à faire (voir `docs/vehicle-calibration.md`).

## Habitacle et visuels

Bloc `visual` du `vehicle.json`. Nœuds de `visual.nodes` : `Asset/Cabin/Harness`, `Asset/Cabin/WindowNet`, `Asset/Cockpit/CenterMirror`, `Asset/Body/Windshield`, `sideMirrors` = `Asset/Body/MirrorLeft|MirrorRight`. `rearCameraScreen` = `Asset/Body/Object_178` (petit écran incurvé du tableau de bord, 15 × 9 cm, sous le rétroviseur, matériau d'origine `WorldGridMaterial` : il affiche la caméra arrière, indépendamment du rétroviseur ; à valider en jeu). `centerMirrorMode` = `"mirror"`, décalage `centerMirrorYawDegrees/PitchDegrees` laissé à 0 (visée automatique depuis `DriverEye` ; capture contrôlée, à affiner en jeu).

- **Essuie-glaces** (`visual.wipers`, deux balais, un moteur) : `Body/WiperLeft` (pivot `WiperPivot`, x = −0,675) et `Body/WiperRight` (pivot `WiperPivot2`, x = 0,236), tandem (`phaseDeg` 0), moteur `WiperMotor` sous la baie entre les pivots (x = −0,22 ; y = 0,70 ; z = −0,70).
  - Repère de vitre des marqueurs, mesuré sur le pare-brise du GLB : normale +Y = (0 ; 0,855 ; −0,519), soit 31° sur l'horizontale ; +Z = haut de la vitre, +X = droite.
  - Axe de rotation de chaque bras (enfant `Axis` du marqueur de pivot) : la vitre est bombée (normale locale à 15° de la normale moyenne sur les bords) et les pivots sont au pied de la vitre, donc l'axe est calé pour que le balai reste sur le verre : gauche (−0,323 ; 0,685 ; −0,653), droite (0,068 ; 0,643 ; −0,763) en repère du modèle, soit 22° et 19° de la normale moyenne. Sur tout le balayage, l'écart médian du balai à la vitre reste à 13 mm de celui de la pose du modèle ; une extrémité du balai gauche s'enfonce de 19 mm au plus en fin de course (balai rigide sur une vitre à double courbure).
  - Pose : le modèle est sculpté balais garés, bras horizontal vers la droite (bras à 9° (gauche) et 38° (droit) au-dessus de l'horizontale de la vitre, soit +81° / +52° du haut de la vitre) : `restAngleDeg` 0 (pose du modèle = parking), balayage vers le haut `sweepAngleDeg` −75 (gauche) et −55 (droit).
  - Emprise calculée sur les sommets : balai gauche dans x ∈ [−0,75 ; −0,10], hauteur de vitre ≤ 0,61 m (vitre : x ±0,77, 0,66 m) ; balai droit dans x ∈ [0,16 ; 0,75], hauteur ≤ 0,44 m. Les balais ne se croisent pas (écart en x ≥ 0,32 m sur tout le balayage).
  - `radiusMeters` 0,60 / 0,50 et `preloadNewtons` 10 : **estimations** (longueurs de bras 0,81 / 0,66 m) ; cadences, moteur et frottement **repris de la Porsche** ; amplitudes et phase à confirmer sur vidéo de l'AMG GT3 Evo (non faites).
  - Écart au contrat : le marqueur n'est pas aligné sur le bras (+Z = haut de la vitre, comme la Porsche), car la physique ignore `restAngleDeg` et pose le bras garé le long de +Z ; avec +Z le long du bras horizontal, la gravité latérale fait dériver le balai à l'arrêt (27 mm, `tests/godot/verify_wiper.gd` en échec). La pose du bras étant lue sur le maillage, la zone essuyée sous la pluie part quand même du balai garé.
- **Son** (`audio.wipers`) : repris de la Porsche (timbre), à régler en jeu.
- **Peluche** (`visual.keychain`) : `props/capybara_plush.glb` copié de la Porsche ; marqueur `Keychain` (0 ; 1,014 ; −0,121), sous la face avant du boîtier du rétroviseur central (bornes du boîtier : y 1,014–1,105, z −0,121 à −0,059).
- **Éclairage d'habitacle** (`visual.cabinLighting`) : reprise de la Porsche (couleur, énergies), boîte 2,1 × 1,35 × 2,8 m centrée à (+0,4 ; −0,275 ; −0,055) de l'œil (le conducteur est à x = −0,40), calée sur l'emprise des pièces de `visual.nodes.cabin` (`Asset/Cockpit`, `Asset/Cabin`, `SteeringWheel` et les maillages de `Asset/Body` aux matériaux d'intérieur : sièges, console, châssis intérieur, arceau, pédalier).
- **Déformation des pneus** (`visual.tireDeformation.tireMeshes`) : `TireFrontLeft|FrontRight|RearLeft|RearRight` (relatifs au groupe de roue).
- **Contrôles** : `--check-vehicle mercedes_amg_gt3` PASS ; `tests/godot/verify_wiper.gd`, `verify_tire_deformation.gd` et `verify_center_mirror.gd` PASS avec la Mercedes comme cible ; capture intérieure (rétroviseur central, peluche, rétroviseurs de portière) vérifiée. Réserves : les balais sont masqués par la planche de bord en vue intérieure (vérification géométrique seulement) ; harnais et filet de vitre à confirmer en jeu (le GLB ne contient pas de harnais distinct, voir réserve 2).

## Aérodynamique

Aucune donnée publiée de traînée ni d'appui n'a été trouvée pour l'AMG GT3 Evo (recherche web : seulement des descriptions qualitatives des flics, du splitter et des tabliers de 2020). Tout ce qui suit est donc **estimé** ; les mesures de géométrie viennent du GLB.

- **Mesures GLB** (`tools/content/analyze_vehicle_aero.py ... --length 4.645 --wheelbase 2.63 --axle-midpoint 0.0358`, roues exclues par `Rim|Tire|Wheel(Front|Rear)` car le motif par défaut attrape `SteeringWheel`) : surface frontale 2,257 m², garde au sol de la caisse 68 mm, porte-à-faux avant 0,972 m / arrière 1,043 m, emprise X de −2,358 à +2,287 m.
- **Corps** : `areaM2` 2,257 (mesuré), Cx 0,295, soit le même produit SCx de caisse que la Porsche (0,666 m²) ; position (0,05 ; 0 ; 0,45) m, longueur de référence 2,63 m (empattement). Polaire de lacet, amortissements et refroidissement repris de la Porsche (estimation).
- **Carte aéro** : cellules de la Porsche, coefficients multipliés par 2,082 / 2,257 pour conserver les forces avec la nouvelle surface, balance avant relevée de +0,02 (moteur avant, 48 % de masse avant) ; hauteurs de référence 70 / 103 mm (garde mesurée 68 mm à l'avant). Modificateurs de décrochage et de flexion repris de la Porsche.
- **`aerodynamicDragKgPerMeter`** 0,64 kg/m (loi sans bloc aéro, ½ ρ SCx avec SCx ≈ 1,04 m²).
- **Cohérence** (`--calibrate mercedes_amg_gt3`) : SCx 1,04 / 1,03 / 1,02 m² et SCz 2,08 / 2,04 / 1,96 m² à 150 / 200 / 250 km/h, balance avant 45 %. Bilan de puissance à 288 km/h (80 m/s, ≈ 7 480 tr/min, rupteur) : traînée ≈ 323 kW + roulement ≈ 18 kW pour ≈ 360 kW disponibles aux roues, la vitesse de pointe est donc limitée par le rupteur de 6e. Le « vmax » de la calibration (270 km/h) est une valeur en fin de fenêtre d'accélération, pas l'équilibre.
- **Sondes de caisse** : 105 points (`tools/content/generate_chassis_probes.py`, mêmes réglages, `--max-points 128`, pas 0,39 m dessous / 0,73 m dessus), fond plat à 70 mm, nez 110 mm, diffuseur 150–180 mm sur le modèle 3D, qui montre la voiture posée. Les 64 points situés sous 0,20 m sont relevés de l’affaissement statique que le solveur ajoute (46 mm à l’avant, 48 mm à l’arrière) : garde mesurée à l’arrêt de 73 mm. Sans cela le plancher touchait à la limite et la voiture partait en tête-à-queue à la remise des gaz. 16 sphères de collision d'après l'emprise : nez (2,07), coins avant (1,95 ; ±0,72), coins arrière (−2,07 ; ±0,55), flancs (±0,45 ; ±0,75), fond plat, deux sphères de toit (1,21 et 1,17 m), et quatre sphères de passage de roue (rayon 0,20 m, bas à 6 cm ; 1,50 ; ±0,82 et −1,50 ; ±0,80) : une roue entre de 1,3 cm au plus dans un mur avant tout contact de sphère, contre 9,2 cm sans elles.
- **Contrôles** : scénarios « sondes de caisse au repos » (aucun appui après affaissement, 105 sondes) et « virage à grand rayon avec appui aéro (Mercedes-AMG GT3) » : pic 2,01 g à 145 km/h, sans comportement aberrant (la sortie de piste du balayage est le comportement normal du scénario à vitesse croissante, comme pour la Porsche). Calage sur télémétrie : à faire.

## Écran du tableau de bord et réglages du cockpit

**Réglages du cockpit** : ABS 12 niveaux (défaut 8) et antipatinage 12 niveaux (défaut 6), échelles de glissement 1,8 à 0,6 et de vitesse 0,5 à 1,5, comme la Porsche (le nombre de niveaux de l'AMG n'est pas publié : estimation). Répartition de freinage −6 à +6 points par pas de 0,5. Cartographie de pédale : 10 niveaux, défaut 0. Cartographies moteur : `RACE` (neutre), `SAVE` (couple 0,90, débit 0,88, pédale adoucie 1,1), `WET` (couple 0,85, exposant 1,35, débit 0,90), toutes estimées.

**Écran.** `dashboardDisplay` : nœud `Asset/Cockpit/Display` (matériau `MI_Mercedes_AMG_GT3_Evo_Cockpit_Screen`, 138 triangles, plan face au pilote), image 1 024 × 776, gabarit `amg` (imitation de l’écran Bosch de l'AMG GT3 Evo, voir `vehicles/README.md`, « Écran du tableau de bord »), pages `drive`, `tyres`, `timing`, première page `drive`.

- UV mesurées sur le maillage : U de 0,0217 à 0,9839, V de 0,1016 à 0,8303, d'où `uvOrigin` [0,0217 ; 0,8303] et `uvSize` [0,9622 ; −0,7287] (V inversé : V croît avec Y, l'image se lit de haut en bas).
- Rapport 0,9622 / 0,7287 = 1,32, celui de la géométrie (0,118 × 0,089 m), donc l'image 1 024 × 776 n'est pas déformée.
- Le contenu exact des pages de l'unité réelle n'étant pas publié, la disposition est une imitation (estimation) : bandeau ABS, TC, MAP, BB, rapport et vitesse, tour et écart, eau/huile, carburant.
- ABS, TC, réserve de carburant et alarme moteur, sans LED sur ce modèle, s'affichent à l'écran.

**Chrono.** Le modèle n'a pas de second écran : `model.tscn` ajoute un quad `Asset/Cockpit/LapTimer` (0,08 × 0,0203 m, soit le rapport 512 × 130 de l’afficheur de chrono, à (−0,285 ; 0,77 ; −0,157), juste à droite de l'écran et 1 mm devant son plan). `lapTimerDisplay` : UV pleines (0 à 1, quad de Godot, sans transposition). Position et taille sont une estimation à confirmer en jeu.

## LED du tableau de bord

`dashboardLights` : 10 LED `Asset/Cockpit/Led_00…Led_09` (22 triangles chacune, matériau `Interactive_Lights` partagé, dupliqué par LED à l'exécution), de gauche à droite, test de démarrage de 0,9 s.

- Barre de régime (`segmentBar`) relative à `upshiftRpm` : seuils −1 900, −1 600, −1 300, −1 050, −820, −620, −440, −280, −140 et −40 tr/min (hystérésis 75), soit la première LED à environ 5 550 tr/min avec le point de passage de 7 450 tr/min mesuré en 1re (moteur M159, rupteur 7 600 tr/min, ralenti 1 200 tr/min) et les dix LED allumées au point de passage.
- Couleurs : 4 vertes, 4 rouges, 2 bleues (estimation : les couleurs et les seuils exacts de la voiture ne sont pas publiés).
- Au point de passage et au limiteur, la barre clignote à 8 Hz.
- Le modèle ne contient pas d'autres LED : les voyants ABS, TC, limiteur de stand, réserve de carburant et alarme moteur sont montrés par l'écran (`dashboardDisplay`), non par des LED.
- Contrôles : scénario headless « tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3 » et scripts Godot `tests/godot/verify_dashboard_display.gd` et `verify_dashboard_leds.gd`.

## Direction et retour de force

Principe et chasse, pivot, déport, Ackermann (issus de la cinématique) : voir la section [Direction et retour de force](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#direction-et-retour-de-force) de la GT3 R.

| Réglage | Valeur | Source ou estimation |
|---|---|---|
| Rapport de direction (`steeringRatio`) | 13 | estimation |
| Inertie ramenée au volant (`steering.system.inertiaKgM2`) | 0,02 kg·m² | estimation : valeur de la GT3 R (même rapport de direction 13, même classe de masse), sans source Mercedes |
| Frottement de crémaillère (`steering.system.frictionNm`) | 0,07 N·m au volant (avant 0,5) | estimation : valeur de la GT3 R et de la Cup (plan 134), sans source Mercedes ; la zone morte de 0,5 N·m bloquait le volant lâché à 50 km/h (il aurait fallu 0,15 N·m pour passer sous la cible, ci-dessous) et masque les petits signaux ; la chasse de 29 mm diminue encore le rappel ; volant lâché à remesurer |
| Assistance de direction (`steering.assist`) | `kneeNm` 35, `lowSlope` 0,4, `highSlope` 0 : 29 % de l'effort de crémaillère, 14 N·m maximum au volant | estimation : aucune valeur publiée ; assistance linéaire à saturation, calée pour un couple à 1 g de 18 à 20 N·m (avant 39,6) ; type d'assistance estimé |
| Poids de la direction (`cockpit.steeringWeight`) | 0,40 | estimation : conserve le couple à la base à 1 g d'avant (0,19 × 39,6 = 7,5 N·m) pour un couple estimé de 18 à 20 N·m ; à remesurer |
| Amortissement (`steering.system.dampingNmsPerRad`) | 0,7 N·m·s/rad | estimation : valeur de la GT3 R, retenue pour la stabilité du volant lâché ; `Lache50` 0,091 rad (cible 0,03) : écart conservé, le frottement de crémaillère 0,5 N·m (plage publiée 0,3 à 0,8) bloque le volant dans sa zone morte à 50 km/h, et il faudrait descendre à 0,15 N·m pour passer sous 0,03 (scénario « retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h », boucle fermée) |
| Butée de crémaillère (`rackStopRampRadians`, `rackStopDampingNmsPerRad`) | 0,06 rad, 2 N·m·s/rad | défauts du bloc |

Essais restants : réglage fin sur le Moza R12 V2 en jeu (sous-virage, contre-braquage, ABS, vibreurs, volant lâché).

## Suspension et cinématique

Cinématique de double triangle, repère et convention : voir la section [Suspension et cinématique](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#suspension-et-cinématique) de la GT3 R. Les cotes ci-dessous sont des estimations.

- **Train** : double triangle aux deux essieux (hypothèse non sourcée : la base AMG GT est réputée à doubles triangles AV/AR). À confirmer par la fiche d'homologation ou le manuel du constructeur.
- **Cotes utilisées** : empattement 2,63 m, voies 1,665 / 1,625 m (estimations de la fiche) ; rayon de roue 0,346 m ; centre de roue à Y 0,8325 m (avant) et 0,8125 m (arrière).
- **Estimées** : triangle inférieur à 0,145 à 0,16 m du sol, supérieur à 0,50 à 0,52 m ; ancrages au châssis et biellette de direction aux mêmes cotes que la GT3 R ; course de crémaillère 8,9 mm/rad de volant (butée 49 mm) ; combiné et biellette de barre à peu près verticaux. Les ancrages donnent : chasse 0,14 rad, inclinaison de pivot 0,12 rad, déport 10 mm, carrossage statique de −2,8° AV et −2,5° AR et pincement 0,06° sortant AV / 0,12° rentrant AR depuis la campagne « ressenti » (nuls avant), Ackermann d'environ 0,35 (émergent). **Chasse mécanique au sol (campagne « ressenti »)** : 48,7 mm avant (axe `upperOuter` (1,2933 ; 0,50) / `lowerOuter` (1,3433 ; 0,145) contre un centre de roue à x 1,315). Les neuf points avant (triangles, biellette, ressort, barre) sont translatés de −0,020 m en X, `wheelCenter` et `wheelAxis` fixes : chasse au sol 28,7 mm, angle de chasse 8,02°, déport, carrossage, longueur de biellette et Ackermann inchangés. Valeur visée : 28 à 30 mm, **estimation**.
- **Raideurs** (au combiné, rapport de levier appliqué) pour des valeurs à la roue de : ressort 92 / 98 kN/m, barres 22 / 10 kN/m, amortisseur 6,5 kN·s/m. Combiné ressort 203,7 / 211,9 kN/m, amortisseur 14,4 / 14,1 kN·s/m, barre 31,0 / 14,1 kN/m. Le scénario « cinématique des véhicules : points d'ancrage de la Mercedes-AMG GT3 » borne les écarts à la voiture à roue coulissante.
- **Amortisseurs à quatre pentes et butées (estimations)** : Méthode (estimations, aucune courbe d'amortisseur ni butée publiée ; à mesurer sur banc ou télémétrie) : masse suspendue par roue = masse × répartition / 2 − masse non suspendue ; raideur de roulement `k_r = k_roue · k_pneu / (k_roue + k_pneu)` avec `k_roue = k_combiné · rapport²` ; taux d'amortissement de caisse `ζ = c_roue / (2 √(k_r · m_s))`, `c_roue = c_combiné · rapport²`. Avant : `m_s` 278,6 kg, `k_roue` 92,0 kN/m, `k_r` 69,2 kN/m (2,51 Hz), `ζ` linéaire d'origine 0,74. Arrière : 301,9 kg, 98,0 kN/m, 73,2 kN/m (2,48 Hz), 0,69. Loi au combiné (N·s/m, genou 0,05 m/s, compression lente ×1,05, rapide 40 % de la lente, détente ×1,4, détente rapide 45 % de la détente) : AV 15 120 / 6 050 / 21 170 / 9 530 ; AR 14 800 / 5 920 / 20 720 / 9 320. `ζ` compression / détente : AV 0,78 / 1,09 (moyenne 0,93), AR 0,73 / 1,02 (0,87). Énergie dissipée par cycle rapportée à l'ancienne loi linéaire, à 0,05 / 0,075 / 0,10 m/s au combiné : 1,26 / 1,02 / 0,90 sur les deux essieux. Butée de compression : engagement 0,90 de la course du combiné, exposant 3, 12 500 N AV / 9 000 N AR à pleine course, soit environ 2,5 fois la charge quasi statique maximale au combiné (10 290 / 9 140 N) moins le ressort à pleine course (13 000 / 13 690 N). Contrôle de non-engagement : compression statique 29,7 mm AV (31 % de 95 mm) et 30,2 mm AR (32 %) ; charge quasi statique maximale (`C_z·S` maximal de la carte, 2,257 m² × 0,95, balance 0,395 à 0,49, 300 km/h soit 8,9 kN, freinage 1,8 g, CG 0,45 m estimé) : 7,3 kN AV, 79 %, et 6,6 kN AR, 67 %, sous l'engagement. Mêmes hypothèses et mêmes points à contrôler aux essais que la 992 GT3 R.
- **Souplesses (estimations, aucune mesure publiée)** : frottement sec des amortisseurs `suspension.<essieu>.damperFriction` (loi de Dahl, 80 N à l'avant, 70 N à l'arrière, pré-glissement 0,3 mm) ; torsion du châssis `physics.chassis.torsion` (35 000 N·m/° (châssis aluminium et arceau), part d'inertie avant 0,55, amortissement d'environ 3 % du critique, ordre de grandeur public d'une GT3 à arceau 25 000 à 50 000 N·m/°) ; souplesse de train `physicsModel.<essieu>.mount*` (0,035 °/kN de pincement latéral avant (ouverture), −0,04 °/kN arrière, 0,02 °/kN de carrossage, 0,15 mm/kN de recul).
- Essais restants : voir la GT3 R.

## Masses non suspendues et pneus

Masse et répartition statique à l'avant : 1 409 kg / 48 % (1 285 kg à vide + pilote 80 kg + demi-plein 44 kg), estimée. Masse non suspendue par roue AV / AR : 38 / 41 kg (estimation, jantes forgées 18"). Raideur radiale par pneu AV / AR : 280 / 290 kN/m, amortissement radial 1 300 / 1 400 N·m·s⁻¹ (repris de la Porsche, à peine ajustés). Pneus 325/680-18 AV et 325/705-18 AR : rayon retenu 0,346 m pour les deux essieux (680 mm donne 0,340 m, 705 mm donne 0,3525 m), largeur 0,325 m, charge nominale 3 300 / 4 150 N, masse de pneu 13,5 / 14,5 kg. Composé, modèle thermique, usure et plats de pneu (4,5 mm/MJ, 3 mm) repris de la Porsche : **estimations**, sans donnée du manufacturier.

Composés (`physics.tires.compounds`) : `slick` et `wet`, valeurs de la GT3 R reprises par analogie, hors grip latéral du slick et du pluie (2,0 et 1,6, voir « Calibrage réel (sec) ») ([Masses non suspendues et pneus](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#masses-non-suspendues-et-pneus)). Sur l'appui de 120 s du scénario `pneus pluie`, le slick de l'AMG sort de sa fenêtre par le haut : le test thermique ne porte que sur la Porsche.

## Mode nouveau (`physicsModel`)

Le manifeste livré porte le bloc `physicsModel` (révision 1, producteur `tables`) ; sa copie d'origine, sans bloc, est manifeste d'origine retiré (variants/mercedes_amg_gt3.historique.json) (retour arrière, référence de `fingerprints/solver-m1.json`) ; `fingerprints/solver-m1.json` porte les empreintes du mode nouveau.

- **Pneu** (AV / AR, `estimate`, ±25 à 30 %, essai E1, aucune donnée de manufacturier) : `k_z0` 280 / 290 kN/m, `c_z` 1 300 / 1 400 N·s/m et masses non suspendues 38 / 41 kg (manifeste d'origine) ; brosse latérale 7,9 / 8,2 MN/m² (`C_α/F_z` 40 /rad), brosse longitudinale 6,3 / 6,6 MN/m², carcasse 515 kN/m latérale et 480 kN/m longitudinale, `c_ψ` 600 N·m/rad, freins `outboard` : valeurs de la variante GT3 R (pneus de même dimension et même catégorie), reprises sans ajustement sur une observable de voiture complète.
- **Train** : raideurs, amortissement et barres sont déjà exprimés au combiné (voir « Suspension et cinématique ») : produit par le rapport de levier au repos² (0,672² AV, 0,680² AR), ressort 91,9 / 97,8 kN/m, amortisseur 6 496 / 6 511 N·s/m, barre 22,0 / 10,0 kN/m à la roue, soit les valeurs de la fiche à 0,2 % ; aucune conversion à refaire. `steering.front` et `ackermannFraction` n'existent pas : chasse 0,14 rad, pivot 0,12 rad et fuite 10 mm viennent des tables.
- **Crissement** : la saturation publiée par le mode nouveau est plafonnée à 1 (`min(u, 1)`) ; les départs du mode historique (slick 1,15, pluie 0,9) rendaient la voiture muette. `squeal` du slick 0,97 à 1,0 et de la pluie 0,85 à 1,0 (estimations, à régler à l'écoute) ; la copie historique garde 1,15 / 2,5 et 0,9 / 2,0.
- **Assiette** : au repos 70,4 / 102,3 mm (carte aéro 70 / 103 mm, à 3 mm près) ; le manifeste d'origine donne 54,0 / 86,0 mm, 16 mm plus bas, parce que `EstimateStaticRideHeight` prend le ressort au combiné pour une raideur à la roue en mode historique (poids par roue, compressions de 30,5 / 31,0 mm et hauteur du centre de gravité identiques dans les deux modes). Les variations d'assiette (accélération, plongée, écrasement aéro de 100 à 250 km/h) sont celles de l'origine à 4 mm près ; plancher de 36,5 mm au freinage depuis 270 km/h.

Carrossage (plan 120, prompt 08) : le carrossage agit désormais en mode `physicsModel` (changement de comportement voulu, clés migrées de `tires.*Model`). `camberThrustPerRad` 0,3 rad⁻¹, `camberOptimumRad` 0,05 rad, `camberCurvaturePerRad2` 5 rad⁻², identiques à l'avant et à l'arrière : estimation, valeurs de la GT3 R (même catégorie) ; le manifeste n'en portait aucune. La géométrie de l'AMG n'avait pas de carrossage statique modélisé (ΔFy −1,2 N mesuré à 100 km/h) ; elle en reçoit un dans la campagne « ressenti » (voir « Identité de la voiture »). Courbe μ(γ) = μ (1 − k (γ − γopt)²) : −1,25 % de μ à γ = 0 par rapport à l'ancien facteur 1 + k γ² (maximum 1 à l'optimum).

### Qualification (cas retiré avec l'ancien mode)

Trains, assiette, pompage (2,58 Hz, ζ 0,34 contre 2,55 Hz et 0,34 à l'origine, 2,34 Hz analytique), freinage en appui (1,0 à 1,3 g, frein 0,3 à 0,6 : dérive arrière 2,2 à 3,1° contre 2,3 à 3,3°, a_y établie identique), direction (couple de colonne 32,2 / 46,0 / 45,4 N·m contre 33,4 / 46,3 / 46,1, angles de roue à 0,1 %), montes slick et pluie (a_y R 100 m sec 1,45 et 1,19 g contre 1,44 et 1,11 g ; rapport pluie/slick 0,818 pour 0,800 de manifeste ; mouillé R 60 m 0,55 et 0,80 g contre 0,56 et 0,81 g), transition sec/humide (ABS depuis 150 km/h, film de 0,5 mm 12 m après le début du freinage : slick 1,64 g puis 0,53 g, pluie 1,49 g puis 0,89 g, mouillé identique à l'origine), commandes enregistrées (six manœuvres de l'empreinte : vitesse à 1,1 % près (3,9 % pour le slalom, fenêtre de 12,5 s), distance à 1,4 %, écart de glissement des roues arrière (différentiel) à 9 % près). Bandes de `targets/mercedes_amg_gt3.json` (calibrage réel sec, mouillé, QSS, banc de limite) toutes tenues en mode nouveau, sans changement de cible : aucune source publique nouvelle.

### Écarts et issues

- `cockpit : modulateur ABS à cycles` (Mercedes), ECART « vitesse de départ non atteinte » : le pilote de test (cap proportionnel, gaz à fond) ne tient pas la voiture en patinage sur le mouillé (tête-à-queue à 142 km/h). **Réexprimé** : la montée en vitesse se fait sur le sec, le freinage 200-50 km/h sur la surface demandée (Porsche inchangée).
- `crissement des pneus` (Mercedes) : voiture muette en sortie large. **Atteint** par les `squeal` ci-dessus, avec un seuil de départ du slick à 0,95 au moins en mode nouveau (1 au moins en mode historique). Les traces de gomme (`SkidMarkSettings`, départ 1,2) restent muettes pour les voitures du mode nouveau : à traiter avec la revue du parc.
- `cinématique des véhicules : points d'ancrage de la Mercedes` : la voiture à roue coulissante de référence est celle du mode historique, le bloc `physicsModel` y est retiré ; toutes les bandes tenues.
- Assiette au repos 16 mm plus haute que l'origine : **réexprimé** sur la hauteur de référence de la carte aéro (voir plus haut) ; l'effort aéro à une vitesse donnée change donc par rapport à l'origine, sans sortir des bandes D1 et D2.
- Slalom à la limite (`virage-a-la-limite`, ±5,7° de braquage à 197 km/h, 0,4 Hz) : dérive arrière 9,2° contre 5,3° à t = 12 s, puis perte de contrôle au troisième cycle (vitesse finale 94 contre 155 km/h à 22 s). **Rattaché** à la cible D9 (note du fichier), revue du parc au prompt 09 ; comparaison limitée aux 12,5 premières secondes.
- Patinage en virage (`acceleration-en-virage-antipatinage`) : la voiture tourne sur elle-même dans les deux modes après 6 s ; fenêtre de comparaison réduite à 6 s (cap 74° contre 70°).
- `physique : MO1` (monte à bloc de pneu propre) non branché et échecs `json : empreintes` et peluche : préexistants, inchangés.
- Essai en jeu à Sebring : à faire (aucun essai en roulage ici).

## Ralenti

`engine.cylinders` : huit cylindres à allumages réguliers (90°), taux de compression 11,3. Ralenti à 1 200 tr/min, calage à 600 tr/min. Écart entre cylindres 0,02, variabilité d'un cycle à l'autre 0,08 au ralenti et 0,015 à pleine charge : estimations, faute de mesures sur la voiture réelle.

## Arbres de transmission

`gearbox.driveshafts` : 21 000 N·m/rad, 14 N·m·s/rad, jeu total de 2,5°, vus aux roues. Estimations : deux demi-arbres d’acier, joints et boîte en série ; amortissement d’environ 1 à 2 % du critique (acier).

## Audio

**Provenance.** Banque `audio/rss_gtm_mercer_v8.bank` (170 Mo, FMOD Studio, même format 80/70 que la Porsche), non suivie par Git : rangée dans `<dépôt>-ressources` et reliée par `tools/content/sync-assets.ps1` (voir [CONTRIBUTING](../../../docs/CONTRIBUTING.md)). Les dossiers `sound/Mercedes AMG GT3/` ne sont pas suivis non plus ; seul le `.bank` du paquet est utilisé. Les `Master.bank` (43,8 Mo) et `Master.strings.bank` (128 Ko) sont des copies identiques (octet à octet) de celles de la Porsche, dont les 29 GUID de bus, VCA et instantanés sont communs (non relus ici).

**Inventaire** (`tools/fmod_bank_inspect --instances`, sortie dans `artifacts/mercedes-amg-gt3/bank_inventory.json`) : 19 événements, les 11 rôles de `studioEvents` se chargent et créent une instance (0 erreur). Bornes relevées : `rpms` 0–20000 (`engineExt`), `rpms` 0–15000 (`engineInt`), `drivetrain_speed` 0–350 (`transmission`), `speed` 0–500 (`wind`), identiques aux défauts. Aucun `studioParameters` n'est donc déclaré ; les noms de paramètres sont ceux par défaut.

**Bloc `audio`.** `bank`, `studioMasterBanks` (strings puis Master), `studioEvents` (GUID de GUIDs.txt). `studioCabinVibrationGain` 6 et `cabinVibration` sont repris de la Porsche, **estimation non mesurée sur la Mercedes, à régler en jeu** (le V8 et la masse diffèrent). Les réglages communs (`minTireLoadNewtons`, `smoothingSeconds`, `minDistanceMeters`, `maxDistanceMeters`) ne sont pas déclarés : ce sont les défauts documentés, comme pour la Porsche. Crissement : bloc `squeal` de chaque composé (slick 1,15 à 2,5 de saturation, pluie 0,9 à 2,0), **estimation à régler à l'écoute** ; modèle dans [Crissement des pneus](../../../src/RacingGame.Audio/README.md#crissement-des-pneus).
**Pas de turbo.** Le V8 atmosphérique n'a pas d'événement `turbo` ni de `physics.engine.turbo` ; les événements `tractioncontrol_*`, `gear_grind`, `horn`, `door`, `wheel` et `bodywork` ne sont pas branchés, comme pour la Porsche.

**Vérification.** `tests/RacingGame.Audio.Tests/Son/StudioAudioScenarios.cs` vérifie, pour chaque package qui déclare une banque, les deux Master banks, les 11 rôles et un fichier de banque réel (plus de 1 Mo). Essais restants en jeu : niveau du moteur et des vibrations, crissement, et vérification de la lecture réelle dans Godot (`tests/godot/verify_*` non exécutés ici).

## Calibrage réel (sec)

Bandes D1 à D10 et M1 de `targets/mercedes_amg_gt3.json`, mesurées par `--calibrate-real mercedes_amg_gt3 --group dry` (M1 : `--group qss`). Toutes sont dans leur bande ; D4 1,68 g est au bord de [1,35 ; 1,70] (voir « Châssis, freinage, aides »).

| Réglage | Valeur retenue | Bandes touchées | Mesure |
|---|---|---|---|
| `rearModel.nominalLoadNewtons` (équilibre) | 4150 N | D6, D7 | D6 0,318 ; D7 0,376 |
| `massComponents[chassis].inertiaKgM2` z (transitoire) | 1350 kg·m², masse totale inchangée | D8, D10 | D8 0,106 s ; D10 0,071 s |
| slick `tarmacDry` `lateralGrip` | 2,0 | D1, D2, D6, M1 | D1 1,68 g ; D2 1,75 g ; M1 99,3 s |
| pneu pluie `tarmacDry` `lateralGrip` | 1,6 | aucune (rapport pluie/slick 0,8 conservé) | scénario « pneus pluie » |

Le grip latéral du pneu pluie suit celui du slick, car « pneus pluie » exige un rapport de 0,80 (sec) et 1,4 (mouillé).

## Calibrage réel (mouillé)

Mêmes multiplicateurs et même `WetnessReferenceMeters` (0,28 mm) que la GT3 R (classe GT3, sans source propre au manufacturier). Mesure : `--calibrate-real mercedes_amg_gt3 --group wet` (W12, W13 : `--group qss`).

| Réglage | Valeur | Bandes touchées | Mesure (latéral / frein) |
|---|---|---|---|
| slick `tarmacWet` multiplicateurs long / lat | 0,30 / 0,31 | W1, W3, W5 | W1 0,87 / 0,81 ; W3 lat 0,49 ; W5 0,39 / 0,34 |
| pluie `tarmacWet` multiplicateur lat (long 0,662) | 0,56 | W2, W4, W6, W7 | W4 lat 0,56 ; W6 lat 0,51 |
| pluie `evacuationMm` | 0,2 | W8, W9, W10 | W8 1,08 ; W9 0,905 ; W10 0,865 |

M1 99,3 s et D1 à D10 dans leur bande. Balayage d'`evacuationMm` (loi d'aquaplanage graduée, pilote de banc parti en première) : 0,4 donne W8 1,14 et W9 0,969, hors bande ; 0,3 donne W8 1,11 ; 0,25 à 0,27 laissent W8 à 1,10, au ras de la borne ; 0,2 est la première valeur avec de la marge sur W8. W8 dépend peu de l'évacuation sur cette plage. Points ouverts :

- W16 0,571 (bande estimée [0,7 ; 0,92]) : hors bande, déjà 0,60 avec 0,4 mm ; la mesure varie de façon irrégulière avec l'évacuation (0,73 à 0,3 mm), à revoir avec le pilote du banc latéral.
- W4 frein 0,526 et W6 frein 0,494 : estimées, juste sous la borne basse. W4 lat 0,562 et W6 lat 0,505 : estimées, au ras de la borne basse de [0,55 ; 0,78] et [0,5 ; 0,72]. Le grip latéral mouillé de la Mercedes reste sous celui de la GT3 R : 0,60 et 0,55 demanderaient un multiplicateur propre à la voiture, sans source.
- W12 0,425 (bande [0,08 ; 0,3]) et W13 0,797 (bande [0,15 ; 0,65]) : estimées, validation.

## Sources des valeurs

Recherche web du 2026-12-01. Cibles dans `targets/mercedes_amg_gt3.json` : six `sourced` (E6 pour la masse, W8 à W11 et W15 pour le mouillé), le reste `estimate`. Les valeurs ci-dessous sont déjà celles du manifeste.

| Grandeur | Réel (source) |
|---|---|
| Masse | 1 285 kg à vide, sans pilote ni essence (homologation FIA, table SRO ; 24h Series, more-cars.net), soit 1 409 kg en ordre de course : cible E6 |
| Puissance | 550 ch (404,5 kW), 650 N·m, V8 6 208 cm³ (more-cars.net, lapmeta) |
| Réservoir | 120 L (more-cars.net) |
| Pneus | 325/680-18 avant, 325/705-18 arrière (24h Series) |
| Freins | disques 390 mm avant, 355 mm arrière (24h Series) ; couples estimés |
| 0-100 km/h | 3 s dans une base de données (more-cars.net), valeur constructeur non retrouvée : E1 reste `estimate` |
| ABS, antipatinage | présents (ABS à logiciel réglable cité par 24h Series) ; niveaux réglables et réglage autorisé en course non publiés : rien supposé de plus |
| Imola, GTWC Europe Endurance 2020 | pole Audi 1:41.213 ; AMG #88 troisième ; Marciello à 0,017 s du meilleur temps de Q1 (racecar.com) : M1 reste `estimate` (aucun temps AMG publié) |

Introuvables : empattement, voies, répartition des masses, rapports et pont, régime maxi, appui et traînée, pointe, 0-200, décélération et accélération latérale, 200-0, vitesses de virage à Imola.

Sources consultées : [24h Series, Inside the 2020 Mercedes-AMG GT3 Evo](https://www.24hseries.com/news/inside-the-2020-mercedes-amg-gt3-andlsquo-evo-stefan-wendl) ; [more-cars.net](https://more-cars.net/mercedes-amg-gt3-evo__92151) ; [racecar.com, GTWC Imola 2020](https://www.racecar.com/News/92539/motorsport/attempto-racing-audi-on-pole-for-gt-world-challenge-europe). La page Mercedes-AMG Customer Racing renvoie 403.

## Attribution du modèle

« Mercedes AMG GT3 Evo 2020 | www.vecarz.com » par **vecarz** (https://sketchfab.com/heynic), licence **CC BY 4.0** (http://creativecommons.org/licenses/by/4.0/), source : https://sketchfab.com/3d-models/mercedes-amg-gt3-evo-2020-wwwvecarzcom-39e77243109f4e5cb7134b6f31c8f619. Modifications : réorientation, séparation et renommage des pièces, matériaux `BrakeLamps` et `MirrorGlass`, par `tools/content/blender/prepare_amg_gt3.py`. L'attribution est aussi dans `asset.extras` du GLB.

## Masse, ligne droite, pneu sec

Mesures `--calibrate mercedes_amg_gt3` et `--limit mercedes_amg_gt3`. E1 à E6, L1 à L9, L11 et L12 sont dans leur bande : 0-100 3,23 s, 0-200 9,02 s, pointe 271 km/h, sans réglage de moteur, de boîte, de différentiels ni de traînée ; D1 et D2 sont dans « Calibrage réel (sec) » (aucun réglage d'appui). Pneu : slick GT3 de même catégorie que la GT3 R, forme validée de celle-ci reprise ; `nominalLoadNewtons` par essieu (3300 / 4150 N, rapport 1,26 pour les Michelin 600 / 730 daN), charges statiques par pneu AV / AR 3100 / 3360 N avec 48 % à l'avant. Aucune fiche de pneu pour l'AMG.

| Réglage | Valeur | Mesure | Source ou calcul |
|---|---|---|---|
| `massComponents[chassis].massKg` | 940 kg | E6 1409 kg | masse d'homologation 1285 kg, voiture vide sans pilote ni essence : 1285 − moteur 255 − boîte 90 |
| `compound.front.lateralSlidingGripFraction` | 0,80 | L2 0,889 | un slick GT garde 85 à 95 % de son effort latéral à 2·α_pic (Pacejka, chap. 3) |
| `compound.front.tractionSlip.peakSlipRatio` | 0,13 | L6 0,130 ; L7 0,897 | pic longitudinal d'un slick de course à 8-13 % |
| exposant de décroissance de la chasse (retiré au plan 123) | 2,0 (avant 3,0) | L3 0,406 | calé sur la bande de référence, provisoire (plan 119) : `R98` 83,0 %, `MzRatio` 0,502 contre 0,58 avec 3,0 ; plage 2-4, non sourcé |

Restent : L10 147° (cible contestée, voir « Limites connues »).

## Châssis, freinage, aides

Mesures `--calibrate`, `CAL_BALANCE=1`, `CAL_TRAIL=1`, `CAL_TRAIL_CLOSED=1`. D6 à D10 et L8 à L12 sont dans leur bande (hors L10, contestée) ; sous-virage à R80, R160 et R300 (dérive avant 1,8 à 5,2° contre arrière 1,5 à 3,3°, pic arrière 3,6° au plus à 1,65 g), moteur avant stable ; suspension, différentiel, direction et inertie sans retouche. ABS : 200-0 91,2 m contre 107,3 m sans (blocage 0,00 s contre 3,25 s) ; antipatinage sur mouillé 30-100 km/h 7,61 s contre 10,87 s sans.

| Réglage | Valeur | Mesure | Source ou calcul |
|---|---|---|---|
| `frontBrakeTorqueNm` / `rearBrakeTorqueNm` (par roue) | 3300 / 1900 N·m (63 % de couple AV ; 64,5 % de force AV avec rayons 0,340 / 0,355 m) | D4 1,68 g [1,35-1,70] ; D3 1,92 g ; D5 89,1 m ; freinage en appui (1,33 g, frein 0,3) : dérive AR 6,0° | charges dynamiques à 1,7 g : 48 % statique + a·h/L (h 0,436 m, L 2,63 m) donne 76 % idéal ; les GT3 réelles freinent à 58-65 % AV, sous l'idéal, pour garder l'arrière stable avec l'ABS ; 63 % retenu |

## Limites connues

Cibles, bandes et écarts communs aux trois voitures (L9, L10, F1, tour lancé du pilote, T10) : [Références de calibrage](../../../docs/calibration-references.md#écarts-connus).

- Cibles de `src/RacingGame.Harness/targets/mercedes_amg_gt3.json` : 58 cibles, 6 bloquantes (`sourced`), 52 `estimate` (dont M1, D1-D10, W1-W7, W12-W14, W16, E1-E5, T1-T10, F1-F3, L1-L12 : aucune cible du banc de limite n'est `validated`).
- L10 (angle de volant à 2·α_pic, [10-60] °) : 147 °, hors bande, cible contestée (même cause que la GT3 R) ; aucune source ne corrige la bande.
- F1 (couple de colonne à 1 g, R 80 m) : 39,6 N·m contre [5-25] avant la campagne « ressenti » ; depuis chasse au sol 29 mm et assistance (estimation 18 à 20 N·m), non remesuré.
- Freinage : répartition de couple de 3300 / 1900 N·m par roue (63 % à l'avant) calée sur D4 (1,68 g, bande [1,35-1,70], au bord) ; frein, rapports, voies et courbe moteur du mod restent des estimations.
- Masse : 940 kg de châssis (1409 kg en ordre de course) d'après la masse d'homologation de 1285 kg à vide ; le lest de BoP, propre à chaque épreuve, n'est pas compté.
- Tour lancé du pilote à Imola : 2:28,552, soit 49,2 % au-dessus du QSS (M1 dans la bande) ; écart du pilote, pas de la voiture. T10 non mesurable, A1-A4 sans cible.
- Aucun essai en jeu de l'AMG (à faire, à Sebring, mode nouveau).

## Sillage

- `aeroMap.wakeSensitivityFront` 1.5, `wakeSensitivityRear` 1.0 ; `VirtualOriginFactor` 4 (défaut, non modifié).
- Mesuré à 200 km/h en suivant une voiture identique à 10 et 20 m (nez-queue) : perte d'appui totale 19.3 % et 15.1 %, gain de traînée 12.4 % et 9.6 % (S·Cx publié par le solveur 1,035 m²). Scénario « calibrage A5 ».
- Source : estimation de catégorie GT3 (mêmes sensibilités que la GT3 R). Incertitude : ± 5 points de perte d'appui ; confiance `estimate`, aucune donnée publiée ni télémétrie de suivi.

## Groupe motopropulseur

Sources : S1, S2, S8 à S12 (liste sources.md supprimée du dépôt, historique git : 0a6d8488). Aucune mesure exécutée au prompt 11 : valeurs sourcées ou estimées, non ajustées sur une voiture complète. Essais G1 à G6 et B1 à B3 à lancer par `./tools/test.ps1 -Palier unit -Only PowertrainBench` (banc de calibrage du groupe motopropulseur).

| Paramètre | Valeur | Source | Incertitude / statut |
|---|---|---|---|
| Cylindrée, course | 6,208 L ; course 94,6 mm | S9 (M159) | ± 1 mm ; course non revérifiée en ligne |
| Frottements A, C, D, PMEP | A 0,4 bar ; C 0,03 bar/(m/s) ; D 0,0019 bar/(m/s)² ; PMEP 0,6 bar (FMEP ≈ 2,9 bar au rupteur, cohérent avec l'ancien frein moteur de 140 N·m) | S1, S2 ; G2 non exécuté | estimation |
| Inertie moteur | **0,20 kg·m²** (0,24 avant la campagne « ressenti »), plage 0,15 à 0,24 | calcul d'échelle sur la famille Porsche (voir « Identité de la voiture ») | estimation |
| Rapports, pont, rendement | inchangés (2,857 à 1,0 ; 3,4 ; 0,94) | S9 | rendement dans la plage 0,92 à 0,95 ; estimation |
| Couple de frein | inchangé : 3 300 / 1 900 N·m (disques acier 390 / 355 mm) | 24h Series | ± 15 % ; estimation |
| Frein thermique | disque fonte/acier, c 480 J/kg·K, h0 20, 8·v^0,8, ε 0,8, f 0,9 ; μ 0,40 à 20 °C, 0,45 de 150 à 450 °C, 0,25 à 650 °C, μ nominal 0,45 ; disque 9,5 / 7 kg, surface 0,141 / 0,115 m² | S12, catalogue non retrouvé | ± 15 % ; estimation |

Reste à faire : essais G1 à G6 et B1 à B3, contrôles (accélération, Vmax, distance de freinage, température sur relais), contrôle de la courbe d'assistance D1 (non touchée, aucune valeur sourcée), régénération de l'empreinte `solver-m1.json` de la voiture, essai en jeu à Sebring (relais de dix tours : température des disques, distance de freinage au virage 1 aux tours 1, 5 et 10, récupération après un tour lent). Écarts de contrôle à consigner ici après exécution ; aucun `ECART` n'a pu être relevé ni résolu faute d'exécution.

## Identité de la voiture (campagne « ressenti »)

Convention de l'axe de roue : carrossage = −asin(z/|axe|), négatif quand le haut de la roue penche vers l'intérieur (z > 0 à gauche, GT3 R : [0, 0,9992, 0,04] = −2,3°) ; pincement = atan2(x, y), positif rentrant. Vérifié dans `KinematicPose`.

| Réglage | Avant | Arrière | Source |
|---|---|---|---|
| `wheelAxis` | [−0,00105, 0,99881, 0,04885] | [0,0021, 0,99905, 0,04362] | estimation |
| Carrossage statique | −2,8° (avant : [0, 1, 0] = 0°) | −2,5° (avant : 0°) | pratique GT3 ; aucun manuel public trouvé (le site constructeur est inaccessible aux robots) |
| Pincement par roue | 0,06° sortant | 0,12° rentrant | estimation |

Le carrossage avant est volontairement plus faible que −3° (ordre de grandeur de la campagne) : la GT3 R note que −0,06 rad avec −0,6 rad/m de gain fait échouer la cohérence 400 / 4 000 Hz du blocage et l'A/B de Mz(α) ; −0,049 rad reste au-dessous mais n'a pas été mesuré, à contrôler (gain de carrossage de la cinématique AMG non calculé ici). Il est proche de `camberOptimumRad` 0,05 rad (2,9°) : la courbe μ(γ) = μ (1 − k (γ − γopt)²) retrouve +1,25 % de μ en ligne droite et réduit la perte sur la roue extérieure en virage.

Diagnostic du slalom à la limite (dérive arrière 9,2° contre 5,3°, perte de contrôle au troisième cycle, cible D9). Ce que les données possédées permettent de dire, sans mesure :

1. L'AMG roulait sans carrossage ni pincement (axe [0, 1, 0]) alors que le pneu est conçu pour γopt = 0,05 rad. En virage, le roulis rend la roue extérieure moins négative ; sans carrossage statique elle sort de la plage utile. La perte est la même quantité à l'avant et à l'arrière, mais l'arrière, plus chargé en transfert, la subit peut-être davantage : hypothèse, cause plausible de l'écart de 3,9° de dérive, non démontrée. Corrigée ici par −2,5° AR et −2,8° AV (non mesuré : le slalom n'est pas relancé).
2. Pas de pincement arrière rentrant : sans lui, aucune raideur de dérive résiduelle pour amortir un début de survirage au changement d'appui. 0,12° rentrant est ajouté.
3. Le différentiel (précharge 160 N·m, blocage 15,8 % en traction, 9,6 % en lâcher) est du même ordre que celui de la GT3 R ; sa répartition de masse (48 % AV, moteur avant central) charge l'essieu arrière de 52 % contre 61 % sur une Porsche à moteur arrière, ce qui rend le blocage utile en sortie de virage mais n'explique pas un survirage à gaz constants à 197 km/h. Non modifié.
4. Reste hors périmètre de ce chantier : le pneu arrière (`physicsModel.rear`), le gain de carrossage de la cinématique arrière et les masses suspendues, qui relèvent des chantiers pneu et amortisseurs.

Groupe motopropulseur et freins :

- Inertie moteur 0,24 → 0,20 kg·m². Calcul d'échelle : famille Porsche 0,112 pour 4,0 L ; 6,2 L (+55 %) donne 0,17 ; le V8 à manetons croisés porte plus de contrepoids ; l'arbre de transmission du tube de couple, qui tourne à la vitesse du moteur si l'embrayage est bien dans le pont (emplacement supposé, non confirmé) ([Mercedes-AMG Customer Racing : boîte séquentielle à six rapports en pont arrière, tube de couple en carbone](https://www.mercedes-amg.com/en/home/vehicles/customer-racing/mercedes-amg-gt3.html)), ajoute 0,02. Estimation ; plage 0,15 à 0,24.
- Freins : disques acier 390 / 355 mm AV / AR, étriers fixes 6 et 4 pistons : source du modèle spécial « 130Y » (disques carbone sur cette série ; l'acier est imposé par le règlement GT3), non confirmée pour la GT3 Evo de série. Couples 3 300 / 1 900 N·m calés sur D3 à D5. Température : de 250 à 80 km/h, 1 409 kg, 3,05 MJ dont 63,5 % à l'avant, fraction 0,9 : +191 K sur un disque avant (9,5 kg), +150 K sur un arrière (7 kg), borne haute sans aide de l'appui et de la traînée. Réaliste, aucune donnée modifiée.
- Différentiel à rampes, précharge 160 N·m, rampes 81° / 84,5° : propre à la voiture, estimation ; sensibilités du bloc (0,65 / 0,3 / 0,15) sans effet à transmission arrière, **copie assumée**. Le pont en transaxle n'ajoute pas de modèle : l'inertie de l'arbre de transmission est dans l'inertie moteur ci-dessus.
- Boîte : rapports 2,857 à 1,0, pont 3,4, inertie d'entrée 0,06 ; durées de passage à crabots et embrayage (chaleur, assistance) : **copie assumée** des Porsche ; capacité 1 000 N·m (1,54 fois le couple maxi 650 N·m) calculée.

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

L'AMG reçoit en plus les clés absentes par rapport à la GT3 R, reprises d'elle sans mesure propre : `offTrackGrip` (herbe 0,85, terre 0,90, gravier, sable et vibreur 1), `longitudinalRelaxationLengthMeters` 0,05 m et `camberLoadShiftPerRad` 4 (avant et arrière).

## Effets transitoires (campagne « physique 4 », 23 décembre 2026)

- **Retard d'écoulement de l'appui** : `aeroMap.flowLagLengthMeters` 3,0 m (même ordre que la Porsche GT3 R : fond plat et diffuseur de la même classe). Le coefficient de la carte, la balance et les facteurs de sillage rejoignent leur valeur permanente avec une constante L / V (exponentielle exacte, vitesse plancher 10 m/s) ; la pression dynamique n'est pas retardée, et l'état permanent, donc les appuis et la vitesse de pointe, ne change pas. Valeur **estimation** : aucune mesure publique du temps de réponse de l'appui à l'assiette.

- **Carburant mobile** : `fuel.slosh`, réservoir de 0,80 × 0,62 × 0,26 m (129 L bruts pour 120 L ; cote estimée), masse mobile 8 % du carburant à mi-niveau (3,5 kg), amortissement 0,85. Mousse et cloisons des réservoirs de course : effet fortement amorti et modeste, mesuré sur le lacet d'un braquage de 0,025 rad à 45 m/s (écart maximal de l'ordre de 1 % ; réservoir plein ou vide : identique au bit). Toutes valeurs **estimation** : aucune donnée publique de ballottement.

- **Inertie des bras de suspension** : non ajoutée. Ce fichier ne ventile pas la masse non suspendue (`unsprungWheel.massKg`, estimation) : aucune masse de triangle, de biellette ni de pousseur n'est publiée pour cette voiture. Ramenée à la roue (environ le tiers de la masse d'un bras), l'inertie des bras vaudrait 1 à 2 kg, soit moins de 5 % de la masse de roue, sous l'incertitude de ± 25 % de cette estimation, et se confond avec un recalage de `massKg` : l'ajouter à part compterait deux fois ce que ce calage absorbe. À reprendre si une ventilation publiée des masses de roue apparaît.

## Réglages du garage

Bloc `setup` du manifeste : bornes et pas des réglages proposés dans la page **Réglages** du launcher (pression à froid, ressorts, barres antiroulis, amortisseurs, carrossage, pincement, hauteur de caisse aéro, aileron arrière, précharge du différentiel, répartition de freinage de base, rapport final, troisième ressort). Les **plages sont des estimations** : aucune source publique vérifiée, centrées autour de la valeur d'origine du manifeste (±10 à ±40 % selon le réglage). Les valeurs d'origine ne changent pas. Les amortisseurs à quatre pentes et le troisième ressort n'apparaissent dans le garage que lorsque le manifeste porte ces données physiques (blocs `hydraulicDampers` et `heaveSpring`). La hauteur de caisse décale la hauteur lue par la carte aéro, pas la géométrie de suspension ni le centre de gravité. À mesurer : effet réel de chaque plage au volant, plages jugées trop larges ou trop étroites.
