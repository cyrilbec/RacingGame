# Porsche 911 GT3 Cup (992) — fiche de spécifications

Variante : 992 GT3 Cup (992.1, 2021-2025), propulsion arrière, boîte séquentielle à crabots 6 rapports, sans ABS ni antipatinage.

## Sources

- Mod Assetto Corsa `bny_porsche_992_gt3_cup` (`ac_cars/`, non versionné) : modèle kn5 converti en GLB par `tools/assetto_corsa/import_ac_car.py` (skin `MDK_267`, 22,9 Mo), données `data/*.ini` et `*.lut` converties par `tools/assetto_corsa/ac_car_data.py` (plan 26, prompt 04). Auteur et licence du mod : voir le mod ; la GLB et le manifeste en sont dérivés.
- Données Porsche de la 992 GT3 Cup (992.1) : priment sur le mod (colonne « réel »). Elles sont codées dans `REAL_OVERRIDES` du convertisseur.
- Fragment et rapport de conversion : `artifacts/porsche-992-cup/` (non versionné).

## Valeurs : réel contre mod

| Mesure | Réel (retenu) | Mod AC | Remarque |
|---|---|---|---|
| Cylindrée | 3,996 L | — | réel |
| Puissance, couple | 375 kW à 8 400 tr/min, 470 N·m à 6 150 tr/min | courbe `power.lut` × 1,146 (pic 470 N·m à 6 250) | courbe du mod mise à l'échelle du couple réel |
| Rupteur | 8 750 tr/min | `LIMITER` 8 750 | identique |
| Rapports | 3,154 / 2,353 / 1,850 / 1,500 / 1,250 / 1,071 | `GEAR_1..6` | identiques |
| Rapport final | 1,533 × 2,438 = 3,7375 | `FINAL` 3,788 | réel |
| Masse à vide | 1 260 kg | — | réel (environ) |
| Empattement | 2,459 m | `WHEELBASE` 2,453 | réel ; GLB : 2,459 |
| Voies avant / arrière | 1,671 / 1,599 m | `TRACK` 1,671 / 1,599 | mod conservé (voir limites) |
| Pneus | 30/65-18 avant, 31/71-18 arrière | `RADIUS` 0,325 / 0,355 | rayons physiques du mod |
| Freins | 380 mm, étriers 6 et 4 pistons | `MAX_TORQUE` × `FRONT_SHARE` : 2 432 / 1 368 N·m | couples du mod |
| Carburant | 110 L | `MAX_FUEL` 110 L, densité 0,735 : 80,85 kg | densité du jeu (`KG_PER_LITER` ignoré) |
| Direction | assistée électrique | `STEER_RATIO` 13,5, braquage 0,2844 rad | mod |
| Aileron | 11 positions | `[WING_i]` en position du mod | fixe ici |

## Sources du calibrage réel (plan 31, prompt 05)

Recherche web du 2026-12-01. Cibles dans `targets/porsche_992_gt3_cup.json` ; seule E6 est `sourced`. C1 est rétrogradée en `estimate` (source d'origine non reconsultée, pas de rapport dérivé valide entre meetings différents).

- Confirmés par Porsche et stuttcars.com : masse environ 1 260 kg, 375 kW à 8 400 tr/min, 470 N·m à 6 150 tr/min, rupteur 8 750, rapports 3,154 à 1,071, pont 1,533 × 2,438, empattement 2 459 mm, réservoir environ 110 L, pneus 30/65-18 et 31/71-18, freins ventilés 380 × 32 mm. Colonne « réel » ci-dessus inchangée.
- Aides : ABS (Bosch Racing ABS Gen 5) et antipatinage (Porsche Motorsport Traction Control) sont des options d'après-vente, non montées de série. Autorisation en course (Carrera Cup, Supercup) non trouvée : la voiture reste sans ABS ni antipatinage, comme dans le manifeste.
- Imola : pole Carrera Cup Italia, 7 sept. 2024, 1:43.313 (Zendeli, source unique non officielle). Rapport avec la GT3 R non dérivé : meetings et séries différents.
- Introuvables : 0-100, 0-200, pointe, décélération et accélération latérale, 200-0, voies (largeurs hors tout 1 920 / 1 902 mm seulement), appui et traînée, vitesses de virage à Imola.

Sources consultées : [Porsche Motorsport, 911 GT3 Cup](https://racing.porsche.com/en-GB/cars/911-gt3-cup-2021) ; [stuttcars.com, GT3 Cup 992.1](https://www.stuttcars.com/porsche-911-gt3-cup-992-specifications-performance/) ; [monacoincrease.com, Carrera Cup Italia Imola](https://monacoincrease.com/zendeli-powers-to-pole-in-pcci-qualifying-at-imola/). La fiche technique PDF de Porsche n'a pas pu être ouverte.

## Rayons de roue

Rayon par essieu (plan 26, contrat « rayon ») : `wheelRadiusMeters` = 0,355 m (arrière, référence de l'essieu moteur), `frontWheelRadiusMeters` = 0,325 m. Dans la GLB, mesurés sur les maillages de pneu : 0,3251 m à l'avant, 0,3536 m à l'arrière ; `visual.importedFrontWheelRadiusMeters` = 0,325 et `visual.importedWheelRadiusMeters` = 0,354.

## Modèle 3D

- GLB : 4,592 m × 2,028 m (rétroviseurs compris) × 1,417 m ; `model.tscn` donne ces dimensions à `VehicleModelNormalizer.gd` (échelle 1). Les roues avant et arrière sont des groupes `WheelFrontLeft`… de la GLB, rattachés aux pivots par le normaliseur ; pneus déformables `tyre_dry_305_680_18_L/R` (avant) et `tyre_dry_315_680_18_L/R` (arrière).
- Centres de roue mesurés (GLB) : avant à X = ±0,7933 m, Z = −1,2295 m ; arrière à X = ±0,7752 m, Z = +1,2296 m.
- Marqueurs de `model.tscn` : `DriverEye` (−0,323 ; 0,958 ; 0,230 après normalisation), `SteeringWheel` (`Asset/COCKPIT_HR/STEER_HR`, inclinaison 14,1°), `BrakeLightLeft` / `BrakeLightRight`, `Keychain` (sous le rétroviseur central). Essuie-glace, rétroviseurs, écran et LED : prompt 08.
- Importé par Godot avec `gltf/embedded_image_handling=3` (textures intégrées, comme la GT3 R).

## Pneus et calage

Fiche `tools/tire_sheets/porsche_992_gt3_cup_dry.json` : celle de la GT3 R avec `radiusMeters` 0,355 et `nominalLoadNewtons` 3 300 (`tyres.ini`), `mu.lateral` et `mu.longitudinal` de la GT3 R multipliés par s. Calage au temps au tour quasi stationnaire à Imola (`--lap … --stage imola_2024`), cible 1,035 entre Cup et GT3 R (1'43"7 en qualification Carrera Cup Deutschland 2024 contre 1'40"3 à la pole GT3 du GT World Challenge Europe) : s = 0,862 avant le plan 20 ; recalculé au prompt 13 à s = 0,84 (D1 1,58 → 1,55 g) : C1 mesuré 1,04 (QSS Cup ÷ QSS GT3 R, bande [1,02 ; 1,05]), la GT3 R inchangée. Avant : GT3 R 1:40.989, Cup 1:44.469, rapport 1,0345. Dichotomie : s = 0,92 donne 1:42.958 (1,0195) ; s = 0,84 donne 1:45.112 (1,0408). Le composé pluie suit la même échelle s. Les autres valeurs du pneu (angle de glissement, relaxation, traînée pneumatique) sont celles du manifeste de la GT3 R.

## Calibrage réel (sec, plan 20 prompt 13)

Bandes D1 à D10, C1, C2 de `docs/calibration-references.md`, mesurées par `--calibrate-real porsche_992_gt3_cup --group dry` (C1 : `--group qss`). Pneu de la GT3 R × s (s = 0,84), sans ABS ni antipatinage. Départ : D1 1,58 g, D6 0,217 °/g et C2 268 km/h hors bande.

| Levier | Avant → après | Bandes touchées | Mesure avant → après |
|---|---|---|---|
| échelle s du grip (slick et pluie, fiche `porsche_992_gt3_cup_dry.json`) | 0,862 → 0,84 | D1, D5, C1 | D1 1,58 → 1,55 g ; D5 113 → 117 m (hors) ; C1 1,03 → 1,04 |
| répartition de freinage `frontBrakeTorqueNm` / `rearBrakeTorqueNm` | 2432 / 1368 → 2318 / 1482 N·m (64 → 61 % avant) | D3, D4, D5 | D5 117 → 110 m ; D3 1,56 g ; D4 1,35 g |
| `rearModel.nominalLoadNewtons` (équilibre) | 3900 → 4400 N | D6, D7, D8 | D6 0,22 → 0,353 ; D7 0,56 → 0,69 ; D8 0,138 → 0,131 s |

Bande encore hors : C2 268 km/h (min 270, estimée, sans levier autorisé). Essai refusé : répartition 2204 / 1596 N·m (D5 105 m, D4 1,45 g, proche de la borne). D2, D8 à D10 restent dans leur bande ; W non traitées ici (prompt 08).

## Calibrage réel (mouillé, plan 20 prompt 08)

Sans ABS : freinage au seuil (pédale de 0,2 à 1, `NaN` si 0,2 bloque déjà). `WetnessReferenceMeters` 0,28 mm, `evacuationMm` du pluie 0,4 comme la GT3 R. Mesure : `--calibrate-real porsche_992_gt3_cup --group wet` (W12, W13 : `--group qss`). Départ (H0 0,15 mm) : 15 lignes W hors, dont W1, W3, W4, W6, W7 frein, W8, W9, W16, W10 et W11 (NaN).

| Levier | Avant -> après | Bandes touchées | Mesure avant -> après |
|---|---|---|---|
| slick `tarmacWet` multiplicateurs long / lat | 0,378 / 0,309 -> 0,44 / 0,29 | W3, W5 | W3 lat 0,36 -> 0,45, frein 0,35 -> 0,48 ; W5 lat 0,33 -> 0,33, frein 0,30 -> 0,36 |
| pluie `tarmacWet` multiplicateurs long / lat | 0,662 / 0,541 -> 0,80 / 0,645 | W2, W4, W6, W7 lat | W4 0,48 / 0,49 -> 0,61 / 0,62 ; W6 0,47 / 0,48 -> 0,56 / 0,60 |
| pluie `evacuationMm` | 1,5 -> 0,4 | W8, W16 | W8 1,15 -> 0,84 ; W16 0,967 -> 0,915 |

Rapports propres à la Cup (écart aux rapports de la GT3 R, raison : ses bandes W restaient hors avec les mêmes rapports, grip Cup plus bas au freinage). Restent hors : W1 lat 0,942 (estimée ; insensible au multiplicateur latéral du slick, de 0,05 à 0,31, et à H0 : le pic latéral à 80 km/h ne dépend pas du profil mouillé à 0,1 mm), W7 frein, W9, W10 et W11 `NaN` (bloquantes pour W9 à W11 : la pédale de recherche à 0,2 bloque déjà quand l'aquaplanage décroche à 105 km/h en H4, 175 km/h en H3, 220 km/h : sans ABS, le banc ne peut pas les mesurer ; la répartition de freinage sèche de la Cup, calée aux bandes D3 à D5, n'est pas touchée), W12 0,348 et W13 0,702 (estimées, validation). D1 à D10, C1 1,04 inchangés ; C2 268 km/h (estimée, hors, voir « Calibrage réel (sec) »).

## Aérodynamique

Mesures GLB (`tools/analyze_vehicle_aero.py --length 4.592 --wheelbase 2.459 --axle-midpoint 0.0172`, roues exclues par `Rim|Tire|tyre|Wheel(Front|Rear)`) : surface frontale 2,163 m², garde au sol de la caisse 85 mm, porte-à-faux avant 1,049 m, arrière 1,084 m, emprise X de −2,313 à +2,279 m.

Cibles du convertisseur (m²) : `claFront` 0,6488, `claRear` 1,1303, `cdaBody` 0,6752, `cdaWings` 0,205. `aeroMap` de la GT3 R mise à l'échelle : coefficients de référence (hauteurs 0,07 / 0,103 m) 0,9953 d'appui, 0,1765 de traînée, équilibre avant 0,4270 ; k_appui = 0,8264, k_traînée = 0,5368, équilibre avant décalé de −0,0623 (borné [0,2 ; 0,8]). `body.areaM2` = 2,163 m², `body.dragCoefficient` = 0,3122 (cdaBody / A) ; les coefficients de vol libre de la carte suivent les mêmes facteurs.

## Contact de caisse

115 sondes `chassisGroundProbes` (`tools/generate_chassis_probes.py --length 4.592 --axle-midpoint 0.0172 --max-points 128`, pas 0,35 m dessous, 0,66 m dessus, point le plus bas 101 mm). Les 12 sphères `chassisCollisionSpheres` de la GT3 R sont remises à l'échelle de l'emprise des sondes (X avant ×0,986, arrière ×0,961, |Y| ×0,960, Z ×1,070, rayons ×0,977).

## Configuration sans ABS ni antipatinage

`driverAids`, `cockpit.abs` et `cockpit.tractionControl` sont absents du manifeste (décision : configuration de course ; le mod active l'ABS, ignoré). Le chargeur ne crée aucune aide par défaut (`Abs = DriverAids?.Abs`) ; le contrôle « cockpit : 992 Cup sans ABS ni TC » (`CockpitScenarios.CupWithoutAids`) vérifie que les specs et les réglages du cockpit sont sans ABS ni TC. La répartition de freinage, la pédale et la cartographie fixe restent offertes.

## Valeurs de repli

- Suspension : raideurs et amortissements du mod hors plage (`SPRING_RATE` 1 336 N/m) : valeurs de la GT3 R × (masse suspendue par roue Cup / GT3 R) ; course 0,095 m de la GT3 R.
- Copiés de la GT3 R : `upshift`, `damage`, `pitLimiter`, `engineThermal`, `steering.system`, cockpit hors ABS et TC, durées de passage, frein moteur, niveau de carburant bas (8 L).
- Pincement (`TOE_OUT`) : pas de clé dans le manifeste, non reporté.

## Limites connues

- Pneu : modèle thermique de la GT3 R aux dimensions et inerties du mod ; adhérence calée sur le temps au tour (s = 0,862, voir « Pneus et calage »), non issue d'AC.
- `aeroMap` de la GT3 R mise à l'échelle, non mesurée en soufflerie.
- Voies : la GLB mesure 1,587 m (avant) et 1,551 m (arrière) entre centres de roue, contre 1,671 et 1,599 m dans les données du mod. Le manifeste garde les valeurs du mod (la cinématique du double triangle en dépend) ; l'écart visuel est de 4 à 2,4 cm par roue, et le contrôle de voie du contrat modèle (±0,03 m) n'est pas tenu à l'avant.
- Les chemins de nœuds du `model.tscn` (`Asset/COCKPIT_HR/STEER_HR`) et les pivots attendent un contrôle en jeu ; son, habitacle et essuie-glace : prompts 07 et 08.

## Contrôles

- Import Godot (`--headless --import`) : GLB importée, sans extraction de textures.
- `python tools/validate_vehicle_schema.py` : aucune erreur propre à la Cup (les seules erreurs, `tarmacDry`/`tarmacWet`, existent déjà sur la GT3 R et l'AMG).
- Scénarios headless ciblés : empreinte du solveur de la Cup (400 et 1 000 Hz) enregistrée, cas « cockpit : 992 Cup sans ABS ni TC ».
