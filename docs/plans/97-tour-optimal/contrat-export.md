# Contrat — export vers l'optimiseur

Lu par les prompts 02, 03, 05. Un prompt peut ajouter, pas renommer. Dossier de travail : `artifacts/optimal/<stage>/<vehicule>/` (non commité).

## Commande headless

`--export-mltp --vehicle <id> --stage <id> [--out <dossier>]` écrit `track.json`, `vehicle.json`, `ident.json`.

## `track.json`

`{ "schemaVersion":1, "stageId", "loop":true, "spacingMeters":5, "limits":"Curbs", "carHalfWidthMeters", "nodes":[ { "s", "x", "y", "z", "heading", "curvature", "slope", "bank", "left", "right" } ] }` : `s` station (m) ; `x, y, z` axe du couloir (ISO, m) ; `heading` (rad, depuis +X, sens trigonométrique) ; `curvature` (1/m, + à gauche) ; `slope` (rad, + en montée) ; `bank` (rad, + quand le bord gauche est plus haut) ; `left`, `right` limites du couloir en décalage signé (+ à gauche, m), déjà rétrécies de la demi-largeur de voiture. Source : `DrivableCorridor` et `TrackLimits.Curbs`.

Ajout (lissage de la courbure, plan 97) : `track.json` porte `curvatureSmoothingMeters` (85 m = 17 nœuds) et `curvature` est lissée à l'export. Brute, la variation de cap sur deux pas d'Imola oscille sur les lignes droites (rms 0,0058 1/m contre 0,0009 à Sebring, 34 % de changements de signe entre nœuds contre 7 %, rayon minimal fictif de 11 m) et le quasi-statique de l'axe variait de 141 s (brut) à 107 s (moyenne sur 13 nœuds). Lissage : ajustement polynomial local de degré 2 sur ±8 nœuds (Savitzky-Golay, c_j = 3(3m²+3m−1−5j²)/((2m−1)(2m+1)(2m+3)), m = 8 ; indices cycliques sur une boucle, bords répétés sinon), déterministe. Fenêtre retenue : la plus étroite qui ramène le bruit des lignes droites d'Imola à 0,0014 (Sebring brut : 0,0009) en gardant les pics d'un circuit propre à 1 % près (Sebring : 0,0342 -> 0,0340, rayon mini 29,4 m). Noyau de somme 1 : un arc de rayon constant et la somme sur la boucle (2π) restent exacts ; le noyau dépasse de 7 % sur un échelon de courbure (ovale R 90 m : pic 1,074/R). Imola : rayon mini 23,5 m, 20 % de changements de signe, quasi-statique de l'axe 116,1 s (0,962 de 120,712 s) ; Sebring 118,5 s (0,978 de 121,217 s).

## `vehicle.json`

Specs utiles : `massKg` (pilote compris), `wheelbaseMeters`, `frontWeightFraction`, `cogHeightMeters`, `frontTrackMeters`, `rearTrackMeters`, `yawInertiaKgM2` (specs ou mesure), `steeringRatio`, `maxSteerWheelRad`, `brakeBiasFront`, `rollStiffnessFrontFraction` (specs, sinon 0,5), `wheelRadiusMeters`.

## `ident.json` (mesures sur le solveur, pneus à température de fonctionnement)

- `aero` : pour v ∈ {20, 30, 40, 50, 60, 70} m/s en ligne droite stabilisée : `downforceFrontN`, `downforceRearN`, `dragN`.
- `power` : `maxDriveForceN[v]` par pas de 2 m/s (accélération pleine, toutes vitesses engagées, traînée et roulement retranchés) ; `maxBrakeForceN[v]` idem au freinage maximal sans blocage.
- `skidpad` : pour v ∈ {15, 25, 35, 45, 55, 65} m/s, rampe de braquage lente : échantillons par essieu `{ slipAngleRad, lateralForceN, normalLoadN }` (télémétrie du solveur).
- `longitudinal` : freinage et traction en ligne droite : échantillons par essieu `{ slipRatio, longitudinalForceN, normalLoadN }`.
- `ggv` : enveloppe de référence du solveur (`MeasureEnvelope`, pneus froids, `ay` extrapolé en v²) : pour v ∈ {20, 35, 50, 65} m/s, `ayMaxMps2`, `axMaxMps2`, `axMinMps2`.
- `ggvWarm` (prompt 04) : même forme, mesuré dans les conditions de l'identification (pneus chauds), référence de `validate` : `ayMaxMps2` = pic de la force latérale des pneus / masse (skidpad à la vitesse, ceux de `skidpad` réutilisés), `axMaxMps2` et `axMinMps2` = accélération mesurée par tranche de 2 m/s dans les essais de puissance, lissée sur 5 tranches (10 m/s) puis interpolée à v.

Précisions (prompt 02) : `ident.json` porte aussi `schemaVersion`, `warmup` (durée, températures des quatre pneus, `settled`, `reachedOptimal` ; depuis le plan 98, `Warm` part des couvertures et `reachedOptimal` est exigé) ; `power` porte `speedStepMps` (2) et deux tableaux indexés par tranche (valeur `k` = vitesse 2k m/s), forces des pneus sommées sur les quatre roues (freinage en valeur positive) ; `skidpad` : entrées `{ speedMps, peakLateralMps2, rampSeconds, front[], rear[] }`, virage à gauche, valeurs absolues, un échantillon par 0,1 s ; `longitudinal` : `{ traction:{front,rear}, braking:{front,rear} }`, un échantillon par 0,05 s ; `ggv` : `axMinMps2` négatif ; `curvature` est la variation de cap sur deux pas (négative sur un circuit horaire comme Sebring).

Ajouts du prompt 04 : `power.accelerationMps2` et `power.decelerationMps2` (accélération nette mesurée par tranche de 2 m/s, mêmes tranches que les forces, décélération positive) ; chaque échantillon de `longitudinal` porte `speedMps` ; `skidpad` compte une vitesse de plus (65 m/s, haut du g-g-v : hors de la plage, l'appui en virage extrapolé s'écartait de 4 %).

Ajouts du prompt 03 (la température des pneus varie d'un essai à l'autre : rampe de skidpad, freinage, traction échauffent la gomme de 60 à 160 °C, au-delà de la fenêtre optimale 65-100 °C, et le grip du solveur en dépend) : chaque échantillon de `skidpad` et de `longitudinal` porte `tireTempC` (moyenne de l'essieu) et `gripFactor` (grip thermique × pression × usure du solveur, mêmes lois que `VehicleSimulator.TireForces`, rapport de la somme des efforts de l'essieu à la somme des efforts ramenés à la gomme de référence) ; `warmup` porte `optimalMaxC`. `identify` divise les efforts par `gripFactor` : le modèle décrit la gomme de référence, à sa température et sa pression optimales. `ggvWarm.ayMaxMps2` est le pic de la force latérale ainsi ramenée à la gomme de référence.

Ajouts du prompt 04 (écart de `validate` contre `ggvWarm` : GT3 R 6,5 %, Mercedes 10,2 % ; causes dans [contrat-modele.md](contrat-modele.md)) : le skidpad part des couvertures sans montée en charge en huit (la gomme de la rampe lente atteignait 140 à 160 °C, grip du solveur 0,72 : le ramener à la gomme de référence n'est plus fiable, les charges restant celles de l'accélération réelle), tourne le volant à 3 °/s (rampe de 8 à 90 s selon la vitesse ; 0,5 °/s échauffait la gomme de 60 à 140 °C), et s'arrête quand l'accélération latérale ramenée à la gomme de référence retombe de 7 % sous son pic (le critère sur la force brute coupait la rampe avant ce pic). `skidpad` compte huit vitesses : {15, 20, 25, 35, 45, 50, 55, 65} m/s, dont les quatre de `ggvWarm`. `ggvWarm.ayMaxMps2` = pic de la moyenne centrée sur 0,5 s de la même grandeur (le filtre du critère d'arrêt, retardé, sous-estimait de 3 % le pic des rampes courtes à 65 m/s).

