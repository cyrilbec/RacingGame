# Porsche 911 GT3 Cup (992) — fiche de spécifications

Variante : 992 GT3 Cup (992.1, 2021-2025), propulsion arrière, boîte séquentielle à crabots 6 rapports, sans ABS ni antipatinage.

## Sources

- Mod Assetto Corsa `bny_porsche_992_gt3_cup` (`ac_cars/`, non versionné) : modèle kn5 converti en GLB par `tools/content/assetto_corsa/import_ac_car.py` (skin `MDK_267`, 22,9 Mo), données `data/*.ini` et `*.lut` converties par `tools/content/assetto_corsa/ac_car_data.py`. Auteur et licence du mod : voir le mod ; la GLB et le manifeste en sont dérivés.
- Données Porsche de la 992 GT3 Cup (992.1) : priment sur le mod (colonne « réel »). Elles sont dans `tools/content/assetto_corsa/overrides/porsche_992_gt3_cup.json` (masse, empattement, cylindrée, rupteur, pont, échelle de couple 1,146).
- Fragment et rapport de conversion : `artifacts/porsche-992-cup/` (non versionné).

## Valeurs : réel contre mod

| Mesure | Réel (retenu) | Mod AC | Remarque |
|---|---|---|---|
| Cylindrée | 3,996 L | — | réel |
| Puissance, couple | 375 kW à 8 400 tr/min, 470 N·m à 6 150 tr/min | courbe `power.lut` × 1,146 (pic 470 N·m à 6 250) | courbe du mod mise à l'échelle du couple réel |
| Rupteur | 8 750 tr/min | `LIMITER` 8 750 | identique |
| Rapports | 3,154 / 2,353 / 1,850 / 1,500 / 1,250 / 1,071 | `GEAR_1..6` | identiques |
| Rapport final | 1,533 × 2,438 = 3,7375 | `FINAL` 3,788 | réel |
| Masse | 1 260 kg à vide | — | réel (environ), sans pilote ni essence : 1 377 kg avec le pilote et un demi-plein (voir « Masse, ligne droite, pneu sec ») |
| Empattement | 2,459 m | `WHEELBASE` 2,453 | réel ; GLB : 2,459 |
| Voies avant / arrière | 1,671 / 1,599 m | `TRACK` 1,671 / 1,599 | mod conservé (voir limites) |
| Pneus | 30/65-18 avant, 31/71-18 arrière | `RADIUS` 0,325 / 0,355 | rayons physiques du mod |
| Freins | 380 mm, étriers 6 et 4 pistons | `MAX_TORQUE` × `FRONT_SHARE` : 2 432 / 1 368 N·m | couples du mod ; manifeste : 2 318 / 1 482 N·m par roue (61 % à l'avant), calés sur D3 à D5 |
| Carburant | 110 L | `MAX_FUEL` 110 L, densité 0,735 : 80,85 kg | densité du jeu (`KG_PER_LITER` ignoré) |
| Direction | assistée électrique | `STEER_RATIO` 13,5, braquage 0,2844 rad | mod |
| Aileron | 11 positions | `[WING_i]` en position du mod | fixe ici |

## Sources des valeurs

Recherche web du 2026-12-01. Cibles dans `targets/porsche_992_gt3_cup.json` : six `sourced` (E6 pour la masse, W8 à W11 et W15 pour le mouillé), le reste `estimate`. C1 est `estimate` : source d'origine non reconsultée, pas de rapport dérivé valide entre meetings différents.

- Confirmés par Porsche et stuttcars.com : masse environ 1 260 kg, 375 kW à 8 400 tr/min, 470 N·m à 6 150 tr/min, rupteur 8 750, rapports 3,154 à 1,071, pont 1,533 × 2,438, empattement 2 459 mm, réservoir environ 110 L, pneus 30/65-18 et 31/71-18, freins ventilés 380 × 32 mm.
- Aides : ABS (Bosch Racing ABS Gen 5) et antipatinage (Porsche Motorsport Traction Control) sont des options d'après-vente, non montées de série. Autorisation en course (Carrera Cup, Supercup) non trouvée : la voiture reste sans ABS ni antipatinage, comme dans le manifeste.
- Imola : pole Carrera Cup Italia, 7 sept. 2024, 1:43.313 (Zendeli, source unique non officielle). Rapport avec la GT3 R non dérivé : meetings et séries différents.
- Introuvables : 0-100, 0-200, pointe, décélération et accélération latérale, 200-0, voies (largeurs hors tout 1 920 / 1 902 mm seulement), appui et traînée, vitesses de virage à Imola.

Sources consultées : [Porsche Motorsport, 911 GT3 Cup](https://racing.porsche.com/en-GB/cars/911-gt3-cup-2021) ; [stuttcars.com, GT3 Cup 992.1](https://www.stuttcars.com/porsche-911-gt3-cup-992-specifications-performance/) ; [monacoincrease.com, Carrera Cup Italia Imola](https://monacoincrease.com/zendeli-powers-to-pole-in-pcci-qualifying-at-imola/). La fiche technique PDF de Porsche n'a pas pu être ouverte.

## Rayons de roue

Rayon par essieu (contrat « rayon ») : `wheelRadiusMeters` = 0,355 m (arrière, référence de l'essieu moteur), `frontWheelRadiusMeters` = 0,325 m. Dans la GLB, mesurés sur les maillages de pneu : 0,3251 m à l'avant, 0,3536 m à l'arrière ; `visual.importedFrontWheelRadiusMeters` = 0,325 et `visual.importedWheelRadiusMeters` = 0,354.

## Modèle 3D

- GLB : 4,592 m × 2,028 m (rétroviseurs compris) × 1,417 m ; `model.tscn` donne ces dimensions à `VehicleModelNormalizer.gd` (échelle 1). Les roues avant et arrière sont des groupes `WheelFrontLeft`… de la GLB, rattachés aux pivots par le normaliseur ; pneus déformables `tyre_dry_305_680_18_L/R` (avant) et `tyre_dry_315_680_18_L/R` (arrière).
- Centres de roue dans la GLB (mesurés) : avant à X = ±0,7933 m, Z = −1,2295 m ; arrière à X = ±0,7752 m, Z = +1,2296 m. `model.tscn` les place à Z = −1,2467 m et +1,2124 m (même empattement de 2,459 m, repère décalé de 0,0172 m).
- Marqueurs de `model.tscn` : `DriverEye` (−0,323 ; 0,958 ; 0,230 après normalisation), `SteeringWheel` (`Asset/COCKPIT_HR/STEER_HR`, inclinaison 14,1°), `BrakeLightLeft` / `BrakeLightRight`, `Keychain` (sous le rétroviseur central), `HoodCamera`, `WiperPivot` et `WiperMotor` (essuie-glace `Asset/Wiper` : balai de 0,57 m, repos 80°, balayage −160°). Essuie-glace, rétroviseurs, écran et LED : à valider.
- Ordre des sommets : `import_ac_car.py` le corrige maillage par maillage d'après les normales (le kn5 en inverse certains : habillage de la portière gauche, pneus gauches, ampoules et LED arrière, invisibles de face sinon).
- Importé par Godot avec `gltf/embedded_image_handling=3` (textures intégrées, comme la GT3 R).

## Pneus et calage

Fiche `tools/content/tire_sheets/porsche_992_gt3_cup_dry.json`, alignée sur le manifeste (`tools/content/tire_sheet.py --check` sans écart) : celle de la GT3 R avec, par essieu, le rayon (0,355 à l'arrière, `tyres.ini`), la charge nominale (3 300 N à l'avant, `tyres.ini`) et les paramètres de brosse du manifeste, μ longitudinal de la GT3 R multiplié par s (s = 0,84, soit 1,554) et μ latéral 1,872 (GT3 R × s donnerait 1,848 ; calé sur le chrono de Sebring, voir « Masse, ligne droite, pneu sec »). Le composé pluie suit la même échelle s. Les autres valeurs du pneu (angle de glissement, relaxation, seuils de crissement `squeal`) sont celles du manifeste de la GT3 R ; `squeal` n'a plus d'effet, le crissement est calculé.

Calage de s au temps au tour quasi stationnaire à Imola (`--lap … --stage imola_2024`) : C1 = QSS Cup ÷ QSS GT3 R, bande [1,02 ; 1,05], centrée sur 1,035 (1'43"7 en qualification Carrera Cup Deutschland 2024 contre 1'40"3 à la pole GT3 du GT World Challenge Europe). La GT3 R reste à 1:40.989. Mesures : s = 0,92 donne 1:42.958 (1,0195), s = 0,862 donne 1:44.469 (1,0345), s = 0,84 donne 1:45.112 (1,0408). s = 0,84 est retenu : D1 tient à 1,55 g et C1 mesuré vaut 1,04.

## Calibrage réel (sec)

Bandes D1 à D10, C1 et C2 de `targets/porsche_992_gt3_cup.json`, mesurées par `--calibrate-real porsche_992_gt3_cup --group dry` (C1 : `--group qss`). Pneu de la GT3 R × s (s = 0,84), sans ABS ni antipatinage. D1 à D10, C1 (1,04) et C2 (268 km/h, bande estimée [265 ; 295]) sont dans leur bande.

| Réglage | Valeur retenue | Bandes touchées | Mesure |
|---|---|---|---|
| échelle s du grip (slick et pluie, fiche `porsche_992_gt3_cup_dry.json`) | 0,84 | D1, D5, C1 | D1 1,55 g ; C1 1,04 |
| répartition de freinage `frontBrakeTorqueNm` / `rearBrakeTorqueNm` | 2318 / 1482 N·m (61 % avant) | D3, D4, D5 | D3 1,56 g ; D4 1,35 g ; D5 110 m |
| `rearModel.nominalLoadNewtons` (équilibre) | 4400 N | D6, D7, D8 | D6 0,353 ; D7 0,69 ; D8 0,131 s |

Essai refusé : répartition 2204 / 1596 N·m (D5 105 m, D4 1,45 g, proche de la borne).

## Calibrage réel (mouillé)

Sans ABS : freinage au seuil (pédale de 0,2 à 1, `NaN` si 0,2 bloque déjà). `WetnessReferenceMeters` 0,28 mm (défaut), `evacuationMm` du pluie 0,4 comme la GT3 R. Mesure : `--calibrate-real porsche_992_gt3_cup --group wet` (W12, W13 : `--group qss`).

| Réglage | Valeur retenue | Bandes touchées | Mesure (latéral / frein) |
|---|---|---|---|
| slick `tarmacWet` multiplicateurs long / lat | 0,44 / 0,29 | W3, W5 | W3 0,45 / 0,48 ; W5 0,33 / 0,36 |
| pluie `tarmacWet` multiplicateurs long / lat | 0,80 / 0,645 | W2, W4, W6, W7 lat | W4 0,61 / 0,62 ; W6 0,56 / 0,60 |
| pluie `evacuationMm` | 0,4 | W8, W16 | W8 0,84 ; W16 0,915 |

Ces multiplicateurs sont propres à la Cup (GT3 R : slick 0,30 / 0,31, pluie 0,662 / 0,56) : avec ceux de la GT3 R, ses bandes W restaient hors, son grip étant plus bas au freinage. Points ouverts :

- W1 lat 0,942 : estimée, au ras de la borne haute de [0,7 ; 0,95] ; insensible au multiplicateur latéral du slick (de 0,05 à 0,31) et à H0, car le pic latéral à 80 km/h ne dépend pas du profil mouillé à 0,1 mm.
- W7 frein : hors bande.
- W9, W10, W11 `NaN` (bloquantes, `sourced`) : sans ABS, le banc ne peut pas les mesurer. La pédale de recherche à 0,2 bloque déjà quand l'aquaplanage décroche à 105 km/h en H4, 175 km/h en H3 et 220 km/h. La répartition de freinage sèche, calée sur D3 à D5, n'est pas touchée.
- W12 0,348 (bande [0,08 ; 0,3]) et W13 0,702 (bande [0,15 ; 0,65]) : estimées, validation.

## Habitacle, écran et audio

- Écran : `Asset/COCKPIT_HR/DISPLAY_DATA/Display`, image 1 024 × 390, écran GT3 décrit dans `dashboardDisplay`, pages `race1`, `race2`, `qual` ; pas de boîtier chrono (`lapTimerDisplay` absent).
- LED : 16 LED de régime (`RPM_LED_0` à `RPM_LED_16`, sans la 6) aux seuils absolus de 7 000 à 8 100 tr/min (pas d'environ 75 tr/min, hystérésis 75), clignotement à 8 300 tr/min à 5 Hz ; ni LED d'ABS, d'antipatinage ni de limiteur de stand.
- Visuels : harnais `CINTURE_ON`, filet `CUP_NET`, rétroviseurs `MirrorLeft` / `MirrorRight` et rétroviseur central `CenterMirror` (`"mirror"`), éclairage d'habitacle `visual.cabinLighting` de 1,96 × 1,35 × 3,0 m.
- Audio : tous les sons sont calculés, aucun enregistrement. `cabinVibrationGain` 6, `cabinVibration` et `audio.wipers` identiques à ceux de la GT3 R ([vibrations d'habitacle](../2024_porsche_992_gt3_r/SPECIFICATIONS.md#audio)).

## Aérodynamique

Mesures GLB (`tools/content/analyze_vehicle_aero.py --length 4.592 --wheelbase 2.459 --axle-midpoint 0.0172`, roues exclues par `Rim|Tire|tyre|Wheel(Front|Rear)`) : surface frontale 2,163 m², garde au sol de la caisse 85 mm, porte-à-faux avant 1,049 m, arrière 1,084 m, emprise X de −2,313 à +2,279 m.

Cibles du convertisseur (m²) : `claFront` 0,6488, `claRear` 1,1303, `cdaBody` 0,6752, `cdaWings` 0,205. `aeroMap` de la GT3 R mise à l'échelle : coefficients de référence (hauteurs 0,07 / 0,103 m) 0,9953 d'appui, 0,1765 de traînée, équilibre avant 0,4270 ; k_appui = 0,8264, k_traînée = 0,5368, équilibre avant décalé de −0,0623 (borné [0,2 ; 0,8]). `body.areaM2` = 2,163 m², `body.dragCoefficient` = 0,3122 (cdaBody / A) ; les coefficients de vol libre de la carte suivent les mêmes facteurs.

## Contact de caisse

115 sondes `chassisGroundProbes` (`tools/content/generate_chassis_probes.py --length 4.592 --axle-midpoint 0.0172 --max-points 128`, pas 0,35 m dessous, 0,66 m dessus, point le plus bas 101 mm). Les 12 sphères `chassisCollisionSpheres` de la GT3 R sont remises à l'échelle de l'emprise des sondes (X avant ×0,986, arrière ×0,961, |Y| ×0,960, Z ×1,070, rayons ×0,977), plus quatre sphères de passage de roue (rayon 0,20 m, bas à 6 cm ; 1,40 ; ±0,82 et −1,43 ; ±0,78) : une roue entre de 1,8 cm au plus dans un mur avant tout contact de sphère, contre 18,8 cm sans elles.

## Configuration sans ABS ni antipatinage

`driverAids`, `cockpit.abs` et `cockpit.tractionControl` sont absents du manifeste (décision : configuration de course ; le mod active l'ABS, ignoré). Le chargeur ne crée aucune aide par défaut (`Abs = DriverAids?.Abs`) ; le contrôle « cockpit : 992 Cup sans ABS ni TC » (`CockpitScenarios.CupWithoutAids`) vérifie que les specs et les réglages du cockpit sont sans ABS ni TC. La répartition de freinage, la pédale et la cartographie fixe restent offertes.

## Valeurs de repli

- Suspension : raideurs et amortissements du mod hors plage (`SPRING_RATE` 1 336 N/m) : valeurs de la GT3 R × (masse suspendue par roue Cup / GT3 R) ; course 0,095 m de la GT3 R. Masse non suspendue AV / AR 45 / 56 kg, raideur radiale par pneu 246 / 255 kN/m, amortissement radial 600 N·s/m (valeurs du manifeste).
- Plan 134, estimation propre à la Cup. Frottement de direction ramené de 0,50 à 0,07 N·m selon l’estimation du plan 119. Inertie et amortissement conservés. Au banc à 1 000 Hz, angle résiduel à 50 km/h de 0,17567 à 0,026407 rad et à 150 km/h de 0,017184 à 0,0026144 rad. R98 inchangé à 96,088 %. La cible interne de 0,03 rad à 50 km/h est atteinte. Aucun relevé rFactor 2 Cup comparable.
- Historique du plan 119 : exposant de décroissance de la chasse 2 (avant 3 ; paramètre retiré au plan 123) : calé sur la bande de référence, provisoire, non sourcé (`R98` 82,9 %, `MzRatio` 0,503). `steering.system` reste celui de la GT3 R (estimation) ; `Lache50` 0,185 rad (cible 0,03) : écart conservé, zone morte du frottement de crémaillère 0,5 N·m, couple d'auto-alignement faible à 50 km/h (il faudrait environ 0,07 N·m).
- Copiés de la GT3 R : `upshift`, `damage`, `pitLimiter`, `engineThermal`, inertie et amortissement de `steering.system`, cockpit hors ABS et TC, durées de passage, frein moteur, niveau de carburant bas (8 L).
- Pincement (`TOE_OUT`) : pas de clé dans le manifeste du mod, non reporté ; le pincement statique est désormais porté par l'axe de roue de la cinématique (composante x de `wheelAxis`), voir « Identité de la voiture » ci-dessous.

## Limites connues

Cibles, bandes et écarts communs aux trois voitures (L9, L10, F1, tour lancé du pilote, T10) : [Références de calibrage](../../../docs/calibration-references.md#écarts-connus).

- Cibles de `src/RacingGame.Harness/targets/porsche_992_gt3_cup.json` : 60 cibles, 6 bloquantes (`sourced`), 54 `estimate` (aucune du banc de limite n'est `validated`). P1 et C1 (QSS) sont `estimate` : bande non issue d'un calcul sourcé (meetings et séries différents de la GT3 R).
- Pneu : modèle thermique de la GT3 R aux dimensions et inerties du mod ; adhérence calée sur P1 et D1 (`lateralGrip` 1,872 à l'avant, 1,966 à l'arrière : +5 % pour que le lever de pied en virage ne parte pas en tête-à-queue quand l'arrière chauffe), non issue d'AC ni d'une mesure du pneu réel (donnée directe introuvable).
- Valeurs héritées du mod sans contrepartie réelle (moteur, rapports, différentiels, freins, traînée) : gardées, la mesure `--calibrate` est dans la cible (E1 à E5, D3 à D5).
- `aeroMap` de la GT3 R mise à l'échelle, non mesurée en soufflerie.
- Voies : la GLB mesure 1,587 m (avant) et 1,551 m (arrière) entre centres de roue, contre 1,671 et 1,599 m dans les données du mod. Le manifeste garde les valeurs du mod (la cinématique du double triangle en dépend) ; l'écart visuel est de 4 à 2,4 cm par roue, et le contrôle de voie du contrat modèle (±0,03 m) n'est pas tenu à l'avant.
- L10 (angle de volant à 2·α_pic, [10-60] °) : 156 °, hors bande, cible contestée ; la butée de direction (220 ° de chaque côté) vient avant 2·α_pic. Au banc, 38 ° de volant à 1 g sur R 80 m (GT3 R 27 °) : rapport de direction de 13,5 issu du mod, sans source Porsche, rien retouché. Essai en jeu : « je dois beaucoup braquer » (2026-12-02), à confirmer.
- Masse : 1260 kg à vide, valeur constructeur approchée ; le minimum réglementaire de l'Endurance Cup (1310 kg, caméras et lest compris) est plus haut de 50 kg. Minimum des Carrera Cup et de la Supercup non trouvé.
- Tour lancé du pilote à Imola : 2:41,572, soit 55,1 % au-dessus du QSS ; écart du pilote, pas de la voiture. T10 non mesurable ; A1 à A4 non applicables (ni ABS ni antipatinage).
- Retour de force : ressenti du grip jugé insuffisant en jeu (2026-12-02) ; vibration à l'arrêt de 0,12 N·m efficaces dans la chaîne, à confirmer à la base Moza.
- Les chemins de nœuds du `model.tscn` (`Asset/COCKPIT_HR/STEER_HR`) et les pivots attendent un contrôle en jeu ; son, habitacle et essuie-glace : à valider.

## Mode nouveau (`physicsModel`)

Le manifeste livré porte le bloc `physicsModel` (révision 1, producteur `tables`) ; sa copie d'origine, sans bloc, est manifeste d'origine retiré (variants/porsche_992_gt3_cup.historique.json) (retour arrière, référence de `fingerprints/solver-m1.json`) ; `fingerprints/solver-m1.json` porte les empreintes du mode nouveau.

- **Pneu** (AV / AR, `estimate`, ±25 à 30 %, aucune donnée de manufacturier) : `k_z0` 246 / 255 kN/m et masses non suspendues 45 / 56 kg (manifeste d'origine) ; amortissement radial 600 N·s/m, estimation ; 1 300 / 1 400 N·s/m (GT3 R) n'étaient pas lus ; brosse latérale 7,9 / 8,2 MN/m², longitudinale 6,3 / 6,6 MN/m², carcasse longitudinale 480 kN/m, `c_ψ` 600 N·m/rad, freins `outboard` (variante GT3 R) ; carcasse latérale 250 / 265 kN/m, celle du manifeste d'origine (`carcassStiffnessNPerM`) et non les 515 kN/m de la GT3 R : avec 515 kN/m la colonne vibre à l'arrêt (0,011 N·m efficaces, bande 0,01), avec 250 / 265 kN/m elle est muette.
- **Train** : raideurs, amortissement et barres sont déjà exprimés au combiné ; aucune conversion. Le rapport de levier de la géométrie du mod est 0,603 AV / 0,635 AR, au lieu des 0,67 supposés quand les combinés ont été mis à l'échelle de ceux de la GT3 R : raideur à la roue 69,0 / 92,9 kN/m contre 85,2 / 106,6 attendus de la fiche (-19 et -13 %), amortisseur 5,4 / 5,9 contre 6,5 kN·s/m, barre 22,5 / 8,5 contre 24,8 / 8,8 kN/m. Non corrigé : l'historique et ses bandes D, W et C sont calés sur ces valeurs, un changement de 20 % demande l'essai en jeu. Axe de direction issu des tables (chasse 0,131 rad, pivot 0,157 rad, déport 47 mm, carrossage -0,074 rad) ; ni `steering.front` ni `ackermannFraction` n'existent.
- **Amortisseurs à quatre pentes et butées (estimations)** : Méthode (estimations, aucune courbe d'amortisseur ni butée publiée ; à mesurer sur banc ou télémétrie) : masse suspendue par roue = masse × répartition / 2 − masse non suspendue ; raideur de roulement `k_r = k_roue · k_pneu / (k_roue + k_pneu)` avec `k_roue = k_combiné · rapport²` ; taux d'amortissement de caisse `ζ = c_roue / (2 √(k_r · m_s))`, `c_roue = c_combiné · rapport²`. Avant : `m_s` 216,8 kg, `k_roue` 69,0 kN/m, `k_r` 53,9 kN/m (2,51 Hz), `ζ` linéaire d'origine 0,79. Arrière : 313,1 kg, 92,9 kN/m, 68,1 kN/m (2,35 Hz), 0,64. Loi au combiné (N·s/m, genou 0,05 m/s, compression lente ×1,05, rapide 40 % de la lente, détente ×1,4, détente rapide 45 % de la détente) : AV 15 630 / 6 250 / 21 880 / 9 850 ; AR 15 320 / 6 130 / 21 450 / 9 650. `ζ` compression / détente : AV 0,83 / 1,16 (moyenne 1,00), AR 0,67 / 0,94 (0,80). Ces valeurs partent des combinés actuels de la Cup (rapport de levier 0,603 AV / 0,635 AR) : la remarque ci-dessus sur ces rapports reste valable. Énergie dissipée par cycle rapportée à l'ancienne loi linéaire, à 0,05 / 0,075 / 0,10 m/s au combiné : 1,26 / 1,02 / 0,90. Butée de compression : engagement 0,90 de la course du combiné, exposant 3, 12 000 N AV / 9 500 N AR à pleine course, soit environ 2,5 fois la charge quasi statique maximale au combiné (9 170 / 9 350 N) moins le ressort à pleine course (10 870 / 13 900 N). Contrôle de non-engagement : compression statique 30,8 mm AV (32 % de 95 mm) et 33,1 mm AR (35 %) ; charge quasi statique maximale (`C_z·S` maximal de la carte, 2,163 m² × 0,85, balance 0,31 à 0,41, 280 km/h soit 6,7 kN, freinage 1,8 g, CG 0,45 m estimé) : 6,0 kN AV, 84 % de la course (marge de 6 % seulement : la plus faible des quatre voitures), et 6,5 kN AR, 67 %. Mêmes hypothèses et mêmes points à contrôler aux essais que la 992 GT3 R.
- **Souplesses (estimations, aucune mesure publiée)** : frottement sec des amortisseurs `suspension.<essieu>.damperFriction` (loi de Dahl, 90 N à l'avant, 80 N à l'arrière, pré-glissement 0,3 mm) ; torsion du châssis `physics.chassis.torsion` (32 000 N·m/°, part d'inertie avant 0,45, amortissement d'environ 3 % du critique, ordre de grandeur public d'une GT3 à arceau 25 000 à 50 000 N·m/°) ; souplesse de train `physicsModel.<essieu>.mount*` (0,035 °/kN de pincement latéral avant (ouverture), −0,04 °/kN arrière, 0,02 °/kN de carrossage, 0,15 mm/kN de recul, comme les GT3 : la fiche technique Porsche de la 992 GT3 Cup (12 décembre 2020, newsroom.porsche.com, PI20201212e_TechSpecs) annonce des bras forgés en aluminium optimisés en rigidité et des rotules renforcées, donc pas un train plus souple ; les chiffres restent des estimations).
- **Crissement** : la saturation publiée est plafonnée à 1 (`min(u, 1)`) ; `squeal` du slick 0,97 à 1,0 et de la pluie 0,85 à 1,0 (estimations, à régler à l'écoute) ; la copie historique garde 1,15 / 2,5 et 0,9 / 2,0. Ce bloc n'a plus d'effet sur le son, calculé depuis les efforts ; il reste parce que `physics` signe les lignes IA.
- **Assiette** : au repos 73,6 / 100,5 mm (carte aéro 70 / 103 mm, valeurs de la GT3 R reprises sans mesure sur la Cup, à 5 mm près) contre 53,8 / 80,7 mm à l'origine (`EstimateStaticRideHeight` prend le combiné pour une raideur à la roue) ; poids par roue et compressions identiques (31,6 / 33,8 mm). Plancher de 31,9 mm au freinage depuis 270 km/h (origine 19,0 mm).

Carrossage (plan 120, prompt 08) : le carrossage agit désormais en mode `physicsModel` (changement de comportement voulu, clés migrées de `tires.*Model`). `camberThrustPerRad` 0,3 rad⁻¹, `camberOptimumRad` 0,05 rad, `camberCurvaturePerRad2` 5 rad⁻², identiques à l'avant et à l'arrière : valeurs du manifeste d'origine (estimation, aucune donnée de manufacturier), jusqu'ici lues par l'ancien mode seul. Courbe μ(γ) = μ (1 − k (γ − γopt)²) : −1,25 % de μ à γ = 0 par rapport à l'ancien facteur 1 + k γ² (maximum 1 à l'optimum).

### Qualification (cas retiré avec l'ancien mode)

Trains, assiette, pompage (fréquence et amortissement à 10 % de l'origine), freinage en appui (1,0 à 1,3 g, frein 0,3 à 0,6 : a_y établie identique, dérive arrière à 0,4° près), freinage droit 150 km/h (1,13 g, tangage -0,42° contre -0,43°), direction (couple de colonne à 4 % de l'origine, angles de roue à 0,1 %), montes slick et pluie (a_y R 100 m sec 1,45 et 1,20 g contre 1,43 et 1,13 g ; mouillé R 60 m 0,44 et 0,82 g contre 0,43 et 0,82 g), transition sec/humide (sans ABS : pédale à 0,7, slick 1,28 g puis 0,50 g contre 1,26 et 0,49 g), commandes enregistrées (six manœuvres : vitesse à 1 %, distance à 1 %). Bandes de `targets/porsche_992_gt3_cup.json` (banc réel, banc de limite, calibrage réel sec, mouillé slick et pluie, QSS) toutes tenues en mode nouveau, sans changement de cible : aucune source publique nouvelle.

### Écarts et issues

- Départ à gaz pleins sans antipatinage : en mode nouveau la roue arrière patine à 0,4 à 0,5, perd tout effort latéral (modèle de brosse : effort dirigé par le glissement total) et la voiture part en tête-à-queue vers 70 km/h après 1,5 s ; le mode historique garde un effort latéral et reste droit (il dérive aussi, à 1,8° d'arrière à 2,5 s). **Réexprimé** : les pilotes de test retirent les gaz au-delà d'un patinage de 0,10 à 0,18 (commandes enregistrées de `parc : Cup`) ou de 0,20 à 0,28 (`HandlingBench.PrepareStraight`, sans antipatinage), et le contrat des véhicules ouvre les gaz à 60 % en 1re pour les voitures du mode nouveau sans antipatinage. **À confirmer en jeu** : au départ, la Cup sans aide exige de doser les gaz (réel : une Cup sans TC le demande aussi) ; revue du parc au prompt 09.
- Tangage à 100 et 150 km/h sous gaz pleins : écart de 9 et 5 mm sur le train avant avec l'origine (patinage différent, non suspension) ; la comparaison porte sur 200 et 250 km/h (à 4 mm près).
- Raideur à la roue de 19 % sous la fiche (voir « Train ») : **rattaché** à la revue du parc (prompt 09), sans retoucher les combinés sur cette observable.
- **Chasse mécanique au sol (campagne « ressenti »)** : 45,1 mm avant (axe `upperOuter` (1,2115 ; 0,48) / `lowerOuter` (1,252 ; 0,172) contre un centre de roue à x 1,2295). Les neuf points avant (triangles, biellette, ressort, barre) sont translatés de −0,016 m en X, `wheelCenter` et `wheelAxis` fixes : chasse au sol 29,1 mm, angle de chasse 7,49°, déport de 47 mm, carrossage, longueur de biellette et Ackermann inchangés. Valeur visée : 28 à 30 mm, **estimation**. Couple à 1 g de 19,9 N·m avant, estimé à 13,5 à 15 N·m après (non remesuré). Poids de direction `cockpit.steeringWeight` 0,27 (estimation : conserve le couple à la base de 0,19 × 19,9 = 3,8 N·m). Aucune assistance de direction n'est ajoutée : la fiche dit « assistée électrique » (donnée du mod, sans courbe ni valeur publiée), et la Cup reste dans la bande F1 sans elle. Frottement de crémaillère déjà à 0,07 N·m (plan 134), inchangé.
- Butée de direction (`maximumRoadWheelAngleRadians` 0,2844 rad, `rackTravelLimitMeters` 0,0322 m, 220 ° au volant de chaque côté) : sourcée par la fiche (`STEER_RATIO` 13,5 et braquage du mod, 220 ° / 13,5 = 16,3 ° = 0,2844 rad, et 3,84 rad × 8,38 mm/rad = 32,2 mm), donc laissée telle quelle ; elle vient avant 2·α_pic (L10), écart connu ci-dessus.
- Déport de pivot de 47 mm (GT3 R 12 mm) : points d'ancrage du mod, non sourcés ; identique dans les deux modes (couple de colonne à 4 %).
- Traces de gomme (`SkidMarkSettings`, départ 1,2) muettes pour la Cup en mode nouveau, comme pour l'AMG : à traiter avec la revue du parc (prompt 09).
- `physique : MO1` (monte à bloc de pneu propre) non branché et échecs `json : empreintes` : préexistants, inchangés. Aucun `ECART` des bandes de la Cup en mode nouveau.
- Essai en jeu à Sebring et comparaison répétable à Daytona : à faire (aucun essai en roulage ici).

## Contrôles

- Import Godot (`--headless --import`) : GLB importée, sans extraction de textures.
- `python tools/content/validate_vehicle_schema.py` : les trois manifestes passent sans erreur.
- Scénarios headless ciblés : empreinte du solveur de la Cup (400 et 1 000 Hz) enregistrée, cas « cockpit : 992 Cup sans ABS ni TC ».

## Masse, ligne droite, pneu sec

Mesures `--calibrate porsche_992_gt3_cup` et `--limit porsche_992_gt3_cup`. E1 à E6, L1 à L9, L11, L12 et D1 à D10 sont dans leur bande ; aucun réglage de moteur, de boîte, de différentiels ni de traînée n'a été nécessaire.

| Réglage | Valeur | Mesure | Source ou calcul |
|---|---|---|---|
| `massComponents[chassis].massKg` | 1260 kg | E6 1377 kg ; E1 3,79 s ; 0-200 10,2 s ; pointe 279 km/h | Porsche et stuttcars.com : environ 1260 kg. Lu comme voiture vide : le [règlement 992 Endurance Cup 2025](https://992-endurance-cup.com/gfx/TEAM%20INFO/Regulations/2025_Michelin_992_Endurance_Cup_Technical_Regulations.pdf), art. 1.6.3, impose 1310 kg réservoir vide et sans pilote. Inertie propre proportionnelle à la masse |
| `compound.front.lateralSlidingGripFraction` | 0,80 | L2 0,890 | un slick garde 85 à 95 % de son effort latéral à 2·α_pic (Pacejka, chap. 3), valeur des deux GT3 |
| `compound.front.tractionSlip.peakSlipRatio` | 0,13 | L6 0,130 ; L7 0,897 | pic longitudinal d'un slick de course à 8-13 % |
| `compound.front.lateralGrip` | 1,872 | D1 1,48 g ; D2 1,50 g ; P1 2:02,2 | tour quasi statique à Sebring avec un demi-plein, contre 2:01,667 en qualification réelle (peu d'essence) ; adhérence du slick monotype sous la GT3 ; D1 [1,25-1,55] |
| `compound.rear.lateralGrip` | 1,966 | lever de pied (`lever de pied : virage stabilisé`) | avant × 1,05 (`lateralGripScale` de la fiche) ; le train avant limite toujours, D1 inchangé |

Restent : L10 156° (cible contestée, voir « Limites connues »), W1 lat 0,942 et W12, W13 (voir « Calibrage réel (mouillé) »).

## Sillage

- `aeroMap.wakeSensitivityFront` 1.5, `wakeSensitivityRear` 1.0 ; `VirtualOriginFactor` 4 (défaut, non modifié).
- Mesuré à 180 km/h en suivant une voiture identique à 10 et 20 m (nez-queue) : perte d'appui totale 17.0 % et 13.2 %, gain de traînée 11.0 % et 8.5 % (S·Cx publié par le solveur 0,888 m²). Scénario « calibrage A5 ».
- Source : estimation de catégorie Cup (mêmes sensibilités que la GT3 R). Incertitude : ± 5 points de perte d'appui ; confiance `estimate`, aucune donnée publiée ni télémétrie de suivi.

## Groupe motopropulseur

Sources : S1, S2, S8 à S12 (liste sources.md supprimée du dépôt, historique git : 0a6d8488). Aucune mesure exécutée au prompt 11 : valeurs sourcées ou estimées, non ajustées sur une voiture complète. Essais G1 à G6 et B1 à B3 à lancer par `./tools/test.ps1 -Palier unit -Only PowertrainBench` (banc de calibrage du groupe motopropulseur).

| Paramètre | Valeur | Source | Incertitude / statut |
|---|---|---|---|
| Cylindrée, course | 3,996 L ; course 81,5 mm | S10 | ± 1 mm ; estimation de lecture |
| Frottements A, C, D, PMEP | A 0,4 bar ; C 0,04 bar/(m/s) ; D 0,0025 bar/(m/s)² ; PMEP 0,6 bar (FMEP ≈ 3,4 bar au rupteur, cohérent avec l'ancien frein moteur de 122 N·m ; à 0,9 bar, essayé pour les passages, la voiture dérape de 14° au lever de pied en virage) | S1, S2 ; G2 non exécuté | estimation |
| Inertie moteur | 0,10 kg·m² (0,112 jusqu'au 25 décembre 2026) ; référence de la famille flat-6 Porsche, voir « Identité de la voiture » | estimation du volant monomasse léger et de l'embrayage trois disques (Stuttcars) | estimation |
| Rapports, pont, rendement | inchangés (3,154 à 1,071 ; 3,7375 ; 0,94) | S10 | rapports ± 0,5 % ; rendement dans la plage |
| Couple de frein | inchangé : 2 318 / 1 482 N·m (disques ventilés 380 × 32 mm, étriers 6 et 4 pistons) | S10 | ± 15 % ; calés sur D3 à D5 |
| Frein thermique | disque fonte/acier, c 480 J/kg·K, h0 20, 8·v^0,8, ε 0,8, f 0,9 ; μ 0,40 à 20 °C, 0,45 de 150 à 450 °C, 0,25 à 650 °C, μ nominal 0,45 ; disque 8 / 6 kg, surface 0,129 / 0,10 m² | S12, catalogue non retrouvé | ± 15 % ; estimation |

Reste à faire : essais G1 à G6 et B1 à B3, contrôles (accélération, Vmax, distance de freinage, température sur relais), contrôle de la courbe d'assistance D1 (non touchée, aucune valeur sourcée), régénération de l'empreinte `solver-m1.json` de la voiture, essai en jeu à Sebring (relais de dix tours : température des disques, distance de freinage au virage 1 aux tours 1, 5 et 10, récupération après un tour lent). Écarts de contrôle à consigner ici après exécution ; aucun `ECART` n'a pu être relevé ni résolu faute d'exécution.

## Recentrage et dynamique sur cercle

Comparaison interne du plan 134, sans journal rFactor 2 de la Cup. [FfbCupTests.CompareWheelRates](../../../tests/RacingGame.Reference.Tests/Lents/FfbCupTests.cs) mesure un passage déterministe par variante à 1 000 Hz sur asphalte sec, avec les pneus préchauffés à leur état optimal et la même charge initiale. La cinématique donne des rapports de levier au repos de 0,60294 devant et 0,63471 derrière. Avec la raideur du combiné multipliée par le carré de ce rapport, on retrouve 68,99 et 92,89 kN/m. Les variantes modifient un seul ressort de train à la fois, sans déplacer les ancrages ni toucher aux amortisseurs.

Sur le cercle de 80 m à 1 g visé, la dernière seconde donne 80,34 m et 27,876 m/s, soit 0,986 g. Le rapport instantané au volant, inverse du rapport moyen des deux pivots par radian de colonne, vaut 17,053 dans les trois cas. Le rapport nominal du manifeste est de 13,5. La dérive est celle du pneu avant extérieur en valeur absolue. La rampe séparée sur 24 m donne R98 et le couple brut de colonne 250 ms après le début du débraquage linéaire en 1 s. Le freinage droit de 28,01 à 23,55 m/s en 0,5 s à mi-pédale donne la variation de charge totale avant, variation aérodynamique comprise.

| Raideur roue AV / AR (kN/m) | Volant (°) | Dérive (°) | Lacet (°/s) | R98 (%) | Reprise (N·m) | Charge AV en plus (N) |
|---|---:|---:|---:|---:|---:|---:|
| 68,99 / 92,89 | 37,792 | 1,983 | 19,880 | 96,372 | −19,144 | 1 657 |
| 85,20 / 92,89 | 37,904 | 1,983 | 19,879 | 96,138 | −19,167 | 1 672 |
| 68,99 / 106,60 | 37,691 | 1,984 | 19,880 | 96,474 | −19,054 | 1 650 |

Le réglage livré retrouve le repère interne de 38° à 0,21° près. Les ressorts estimés déplacent R98 de moins de 0,24 point et la reprise de moins de 0,10 N·m en valeur absolue. Ces essais ne permettent pas de choisir une variante plus proche de rFactor 2. On conserve donc les ressorts, les ancrages et la crémaillère de la Cup. Comparer à la jante l’effort au point de corde et le retour à l’ouverture de la direction avant de conclure.

Au [banc de restitution](../../../docs/force-feedback.md#restitution-physique-aux-poids-de-direction-des-voitures), la Cup à chaud avec un poids de direction de 0,19 se recentre à 0,02773 rad à 50 km/h. À effort égal en jeu, vérifier si le conducteur perçoit la perte d’adhérence avant et la reprise au débraquage, puis comparer à un relevé de 992 Cup. Cet essai reste à faire.

Le calibrage strict de la configuration livrée relève 15 écarts informatifs sur 60 bandes mesurées et aucun écart bloquant. Seize bandes restent sans mesure. Le banc de limite relève 19,87 N·m à 1 g et 23 N·m au pic, un rapport L9 de 0,9046 et une dérive arrière de 2,181° au freinage en virage. Ces repères internes ne remplacent pas une mesure de la Cup dans rFactor 2.

## Identité de la voiture (campagne « ressenti »)

Carrossage et pincement statiques : l'axe de roue (`suspension.*.kinematics.wheelAxis`) porte les deux. Convention vérifiée dans `KinematicPose` : carrossage = −asin(z/|axe|), négatif quand le haut de la roue penche vers l'intérieur (z > 0 pour la roue gauche) ; pincement = atan2(x, y), positif pour un pincement rentrant (x > 0 à gauche, la symétrie droite se déduit du miroir de la pose).

| Réglage | Avant | Arrière | Source |
|---|---|---|---|
| Carrossage statique | −4,2° (inchangé, issu du mod) | −3,7° (inchangé) | mod, estimation |
| Pincement par roue | 0,06° sortant (`x` = −0,00105) | 0,12° rentrant (`x` = +0,0021) | estimation de pratique GT3 : la fiche Stuttcars ne donne aucune valeur numérique (réglages ajustables seulement) |

Effet attendu : à 0,12° de pincement le glissement statique est de 2 mrad par roue, l'effort latéral d'environ 100 à 200 N par roue s'annule d'une roue à l'autre et la traînée induite reste sous 1 N ; le pincement arrière stabilise la voiture en ligne droite et au lever de pied. À contrôler en jeu (stabilité au freinage, direction centrée).

Groupe motopropulseur et freins, état au 22 décembre 2026 :

- Inertie moteur 0,10 kg·m² (0,112 jusqu'au 25 décembre 2026 ; 0,1 sur le site), abaissée pour retrouver la chute et le rebond du régime pendant un passage, à couple et frein moteur inchangés, voir « Passages » : elle couvre ce qui tourne côté moteur de l'embrayage (vilebrequin, bielles ramenées, volant moteur, face menante d'embrayage, amortisseur de vibrations, accessoires), l'inertie de l'arbre d'entrée de boîte étant `gearbox.inputInertiaKgM2` (0,008 : arbre et disques seuls, valeur du simulateur keir.is ; 0,055 auparavant). Ordre de grandeur : vilebrequin et accessoires 0,05, volant monomasse léger de 3 à 4 kg environ 0,03, embrayage trois disques 0,02 à 0,03, soit 0,10 à 0,12. Estimation. La GT3 R, même famille de moteur, est ramenée à 0,125.
- Freins : disques 380 × 32 mm AV et AR, étriers 6 et 4 pistons ([Stuttcars](https://www.stuttcars.com/porsche-911-gt3-cup-992-specifications-performance/)). Les couples 2 318 / 1 482 N·m sont calés sur D3 à D5, non recalculés (pas de diamètre de piston publié). Masses de disque 8 / 6 kg et surfaces 0,129 / 0,10 m² : l'anneau de 380/260 mm donne 0,12 m² de faces, vanes comprises 0,129 est cohérent ; estimation.
- Température : freinage de 250 à 80 km/h, 1 377 kg, énergie 2,98 MJ, 61 % à l'avant, fraction au disque 0,9 : +213 K sur un disque avant et +181 K sur un disque arrière (calcul sans aide de la traînée ni de l'appui, donc borne haute). Réaliste ; aucune donnée modifiée.
- Différentiel arrière à rampes : précharge 196 N·m, rampes 78,5° / 82° (blocage 20 % / 14 % du couple). Le manifeste Cup est distinct de la GT3 R (110 N·m, 80° / 84°) ; ordre de grandeur de l'autobloquant mécanique, valeur estimée. Les sensibilités `throttleSensitivity`, `brakeSensitivity` et `steeringSensitivity` ne servent qu'au différentiel central : sans effet sur cette voiture à transmission arrière, **copie assumée**.
- Boîte : rapports 3,154 à 1,071, pont 3,7375 ; durées de passage à crabots (3 / 47 / 17 / 150 ms) : voir « Passages » ci-dessous, aucune valeur publiée.
- Embrayage : capacité 700 N·m (1,5 fois le couple maxi de 457 N·m ; 799 N·m sur le site), la même en glissement, calage des passages. À ne pas relever au-delà d'environ 720 N·m : l'embrayage n'écrête plus le choc du lever de pied et la voiture part à 10° de dérapage en 2e (`LiftOffTests`) ; capacité thermique 850 J/°C, refroidissement 70 s, début de fatigue 145 °C : **copie assumée**.
- Passages (`gearbox.shiftDynamics`), calés le 25 décembre 2026 sur la « Porsche 911 GT3 Cup (992) » du simulateur keir.is, à la demande de l'utilisateur. Papillon et embrayage sont des actionneurs avec leur inertie : papillon 50 ms à l'ouverture et 12 ms à la fermeture, embrayage 15 ms à l'ouverture et 18 ms à la fermeture (30 ms sur le site, dont l'embrayage est plus fort et le moteur moins coupleux), débrayé 67 ms au minimum, rétrogradage tenu jusqu'à l'accord à 60 tr/min près. Embrayage refermé, l'arbre se tord puis se détend et le régime rebondit de plus ou moins 200 tr/min pendant 300 ms : c'est ce rebond qui fait entendre la durée du passage. Le régime découle de tout cela ; écarts au site vérifiés par `PassagesDeReferenceTests` (régime, gaz, embrayage, amplitude du rebond), sur le portage du site vérifié échantillon par échantillon (commit 16597596). Écarts assumés : les pneus du jeu patinent et amortissent l'oscillation des arbres, le site a une adhérence de 1,9 sans glissement ; le couple à haut régime suit la courbe de la voiture (434 N·m à 8 250 tr/min), celle du site est une sinusoïde (environ 280). Référence de simulateur, pas une mesure Porsche.
- Limiteur (`engine.limiter`) : coupure franche de 40 ms à 8 750 tr/min, couple rendu en 10 ms, comme sur le site ; il réduisait le couple dès 8 550 et le rendait en 75 ms. Estimation.
- Remplissage à la reprise (`engine.dynamics.chargeRecoverySeconds` 0,06 s, `chargeDecaySeconds` 0,1 s) : 0,05 et 0,1 s sur le site ; estimation.
- Arbres de transmission (`gearbox.driveshafts`) : 12 000 N·m/rad et 2 N·m·s/rad, vus aux roues : estimations (deux demi-arbres d’acier, joints et boîte en série ; amortissement propre de l’acier, inférieur à 1 % du critique ; 24 000 sur le site, dont les pneus ne glissent pas : ici le glissement du pneu amortit l'oscillation, un arbre plus souple lui rend son amplitude). Jeu total de 1,5° (2,5° sur le site).
- Cylindres (`engine.cylinders`) : six, à allumages réguliers (120°), taux de compression 13,3. Écart entre cylindres 0,02, variabilité d'un cycle à l'autre 0,08 au ralenti et 0,015 à pleine charge : estimations, faute de mesures sur la voiture réelle.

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

Sur la Cup, `peakSlipAngleDegrees` 6,5° vaut pour l'avant et l'arrière (angle de pic mesuré hors jeu : 6,4° avant, 6,8° arrière).

## Effets transitoires (campagne « physique 4 », 23 décembre 2026)

- **Retard d'écoulement de l'appui** : `aeroMap.flowLagLengthMeters` 3,0 m (valeur des GT3 reprise : fond de même longueur). Le coefficient de la carte, la balance et les facteurs de sillage rejoignent leur valeur permanente avec une constante L / V (exponentielle exacte, vitesse plancher 10 m/s) ; la pression dynamique n'est pas retardée, et l'état permanent, donc les appuis et la vitesse de pointe, ne change pas. Valeur **estimation** : aucune mesure publique du temps de réponse de l'appui à l'assiette.

- **Carburant mobile** : `fuel.slosh`, réservoir de 0,80 × 0,60 × 0,24 m (115 L bruts pour 110 L ; cote estimée), masse mobile 8 % du carburant à mi-niveau (3,2 kg), amortissement 0,85. Mousse et cloisons des réservoirs de course : effet fortement amorti et modeste, mesuré sur le lacet d'un braquage de 0,025 rad à 45 m/s (écart maximal de l'ordre de 1 % ; réservoir plein ou vide : identique au bit). Toutes valeurs **estimation** : aucune donnée publique de ballottement.

- **Inertie des bras de suspension** : non ajoutée. Ce fichier ne ventile pas la masse non suspendue (`unsprungWheel.massKg`, estimation) : aucune masse de triangle, de biellette ni de pousseur n'est publiée pour cette voiture. Ramenée à la roue (environ le tiers de la masse d'un bras), l'inertie des bras vaudrait 1 à 2 kg, soit moins de 5 % de la masse de roue, sous l'incertitude de ± 25 % de cette estimation, et se confond avec un recalage de `massKg` : l'ajouter à part compterait deux fois ce que ce calage absorbe. À reprendre si une ventilation publiée des masses de roue apparaît.

## Réglages du garage

Bloc `setup` du manifeste : bornes et pas des réglages proposés dans la page **Réglages** du launcher (pression à froid, ressorts, barres antiroulis, amortisseurs, carrossage, pincement, hauteur de caisse aéro, aileron arrière, précharge du différentiel, répartition de freinage de base, rapport final, troisième ressort). Les **plages sont des estimations** : aucune source publique vérifiée, centrées autour de la valeur d'origine du manifeste (±10 à ±40 % selon le réglage). Les valeurs d'origine ne changent pas. Les amortisseurs à quatre pentes et le troisième ressort n'apparaissent dans le garage que lorsque le manifeste porte ces données physiques (blocs `hydraulicDampers` et `heaveSpring`). La hauteur de caisse décale la hauteur lue par la carte aéro, pas la géométrie de suspension ni le centre de gravité. À mesurer : effet réel de chaque plage au volant, plages jugées trop larges ou trop étroites.
