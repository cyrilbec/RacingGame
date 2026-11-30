# Contrat — conversion des données physiques AC

Lu par les prompts 04, 06, 09. Source : `ac_cars/bny_porsche_992_gt3_cup/data/`, corrigée par les données Porsche de la 992 GT3 Cup (992.1, 2021-2025) quand elles diffèrent : ces valeurs, marquées **réel** ci-dessous, priment sur le mod et sont codées en dur dans un dictionnaire `REAL_OVERRIDES` du convertisseur, séparé de la lecture AC. Données réelles : 3 996 cm³, 375 kW à 8 400 tr/min, 470 N·m à 6 150 tr/min, rupteur 8 750 tr/min, boîte séquentielle 6 rapports à crabots, palettes, rapports 3,154 / 2,353 / 1,850 / 1,500 / 1,250 / 1,071, réduction 1,533 × 2,438, différentiel autobloquant mécanique, environ 1 260 kg, réservoir 110 L, empattement 2,459 m, pneus 30/65-18 et 31/71-18, disques de 380 mm avec étriers à 6 pistons à l'avant et 4 à l'arrière, direction assistée électrique, aileron réglable sur 11 positions, écran couleur Porsche de 10,3 pouces ; ABS et antipatinage en option, **non montés ici**. Repères et grandeurs dérivées : `contrat-repere.md`. Noms de clés : ceux du `vehicle.json` de la GT3 R ; une grandeur AC sans clé équivalente va dans le rapport, elle n'est pas inventée.

## Lecture

- `.ini` : sections `[NOM]`, `CLÉ=valeur`, commentaires après `;`, tabulations et espaces à ignorer ; listes séparées par des virgules ; LUT en ligne `(|x=y|x=y|)`.
- `.lut` : lignes `x|y`, interpolation linéaire, bornée aux extrémités.

## Correspondances (cas de référence entre parenthèses)

| Manifeste | Source AC → formule |
|---|---|
| `drivetrain` | `drivetrain.ini [TRACTION] TYPE` RWD → `"rwd"` |
| `massComponents` | châssis 1 260 kg (**réel**), CG et inertie selon `contrat-repere.md` ; pilote : composante de la GT3 R, `y` = +0,323 ; carburant : `FUELTANK POSITION`, masse = `[FUEL] FUEL` × 0,735 |
| `fuel.capacityKg` | `MAX_FUEL` × 0,735 (80,85) ; densité 0,735 (`KG_PER_LITER=0.79` ignoré) ; autres clés de la GT3 R |
| `wheelbaseMeters`, voies | 2,459 (**réel** ; mod : `WHEELBASE` 2,453), `[FRONT] TRACK` (1,671), `[REAR] TRACK` (1,599) |
| `wheelRadiusMeters`, `tires.radiusMeters` | `tyres.ini [REAR] RADIUS` (0,355) |
| `frontWheelRadiusMeters` | `[FRONT] RADIUS` (0,325) |
| `steeringRatio` | `STEER_RATIO` (13,5) |
| `maximumRoadWheelAngleRadians` | `STEER_LOCK` / `STEER_RATIO` en degrés → rad (0,2844) |
| `engine.torqueCurve` | `power.lut` × 1,146 (pic 470 N·m à 6 250), points de `MINIMUM` à `LIMITER` ; si le schéma limite le nombre de points, un point sur deux |
| `engine.idleRpm`, `redlineRpm` | `MINIMUM` (1 900), `LIMITER` (8 750, égal au **réel**) |
| `engine.displacementLiters` | 3,996 (**réel**) |
| `engine.limiter` | `cutRpm` = `LIMITER`, `softRpm` = cut − 200, `resumeRpm` = cut − 275, durées de la GT3 R |
| `engine.dynamics.inertiaKgM2` | `[ENGINE_DATA] INERTIA` (0,112) ; autres clés de la GT3 R |
| `gearbox.forwardRatios` | `GEAR_1..GEAR_6` ; `reverseRatio` = \|`GEAR_R`\| (3,55) ; `finalDriveRatio` = 1,533 × 2,438 = 3,7375 (**réel** ; mod : `FINAL` 3,788) ; `shiftDynamics.kind` `"dog"` |
| `gearbox.clutch.staticCapacityNm` | `[CLUTCH] MAX_TORQUE` (700) ; reste de la GT3 R |
| `differentials.rear` | `preloadNm` = `PRELOAD` (98), `accelerationLockPercent` = `POWER` × 100 (52), `decelerationLockPercent` = `COAST` × 100 (35) ; sensibilités de la GT3 R |
| `frontBrakeTorqueNm`, `rearBrakeTorqueNm` | `MAX_TORQUE` × `FRONT_SHARE` (2 432) et × (1 − `FRONT_SHARE`) (1 368) |
| `suspension.*.antiRollRateNPerMeter` | `[ARB] FRONT` (35 000), `REAR` (12 500) |
| `unsprungWheel` | `massKg` = `HUB_MASS` (45 / 56), `tireRateNPerMeter` = `tyres.ini RATE` (246 000 / 255 000), `tireDampingNsPerMeter` = `DAMP` (600) |
| `tires.frontModel` / `rearModel` | `widthMeters` = `WIDTH` (0,300 / 0,310), `inertiaKgM2` = `ANGULAR_INERTIA` (1,71 / 1,86), `nominalLoadNewtons` = `FZ0` (3 300) ; reste de la GT3 R (prompt 09 pour l'adhérence) |
| `driverAids`, `cockpit.abs`, `cockpit.tractionControl` | absents : configuration de course sans ABS ni antipatinage (décision de l'utilisateur ; le mod active l'ABS, ignoré). Facultatifs dans le schéma ; le prompt 06 vérifie que leur absence ne crée aucune aide par défaut |
| `upshift`, `damage`, `pitLimiter`, `engineThermal`, `cockpit` (hors TC), `steering.system` | copiés de la GT3 R |

## Cinématique (double triangle)

- `WBCAR_*` et `WBTYRE_*` sont relatifs au centre de roue, en repère AC avec **x vers l'intérieur** de la voiture. Roue avant gauche, centre `C` = (L/2, T_av/2, R_av) en repère physique (origine au milieu de l'empattement, au sol) ; point AC `(x, y, z)` → `C + (z, −x, y)`. Contrôle : `upperInner` y ≈ 0,836 − 0,347 = 0,489.
- `springInner`, `springOuter`, `antiRollOuter` : décalages de la GT3 R par rapport à son `lowerOuter`, réappliqués au `lowerOuter` de la Cup.
- `rackTravelPerSteeringRadian` = 0,0087 × 13,0 / 13,5 = 0,00838 ; `rackTravelLimitMeters` = 0,00838 × `STEER_LOCK` en rad (3,840) = 0,0322.
- Carrossage et pincement statiques : `STATIC_CAMBER` (−4,21° / −3,71°), `TOE_OUT` ; clé de la GT3 R si elle existe, sinon dans le rapport.

## Ressorts et amortisseurs (vraisemblance)

- Rapport de levier MR = distance(axe `lowerInner`, `springOuter`) / distance(axe `lowerInner`, `lowerOuter`). Ressort = raideur à la roue / MR² ; amortissement = ((`DAMP_BUMP` + `DAMP_REBOUND`) / 2) / MR².
- Plages admises à la roue : raideur [30 000 ; 400 000] N/m, amortissement [1 000 ; 30 000] N·s/m. Hors plage (`SPRING_RATE=1336` l'est) : valeur de la GT3 R × (masse suspendue par roue Cup / GT3 R), marquée `repli` dans le rapport.

## Aéro (cibles ; mise à l'échelle au prompt 06)

- Pour chaque `[WING_i]` : A = `CHORD` × `SPAN` ; CL·A = LUT_AOA_CL(`ANGLE`) × `CL_GAIN` × LUT_GH_CL(h) × A, de même pour CD·A avec `CD_GAIN`. h = 0,07 m pour les ailes en avant du CG, 0,10 m sinon. Signe : CL > 0 = appui (contrôle : `wing_rear_AOA_CL.lut` positif à 9°).
- Part avant de l'aile i = (z_i + 0,9934) / 2,459, bornée à [0 ; 1].
- Sortie : `aeroTargets` = `{ claFront, claRear, cdaBody, cdaWings }` (m²).
- Prompt 06 : copier l'`aeroMap` de la GT3 R. Coefficients de référence = interpolation bilinéaire des `cells` aux hauteurs `frontReferenceHeightMeters`/`rearReferenceHeightMeters`. Puis : `downforceCoefficient` × k_df avec k_df = (claFront + claRear) / (A · df_réf) ; `dragCoefficient` × k_d avec k_d = cdaWings / (A · cd_réf) ; `frontBalance` + (claFront / (claFront + claRear) − fb_réf), borné à [0,2 ; 0,8]. A = `body.areaM2` (surface frontale de la GLB Cup). `body.dragCoefficient` = cdaBody / A.

## Rapport

`tools/assetto_corsa/ac_car_data.py <dossier_mod> --out <fragment.json>` écrit le fragment `physics` et `aeroTargets`, puis affiche une ligne par grandeur : clé, valeur AC, valeur convertie, `ok`/`repli`/`sans équivalent`.
