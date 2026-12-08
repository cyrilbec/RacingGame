# Contrat — export vers l'optimiseur

Lu par les prompts 02, 03, 05. Un prompt peut ajouter, pas renommer. Dossier de travail : `artifacts/optimal/<stage>/<vehicule>/` (non commité).

## Commande headless

`--export-mltp --vehicle <id> --stage <id> [--out <dossier>]` écrit `track.json`, `vehicle.json`, `ident.json`.

## `track.json`

`{ "schemaVersion":1, "stageId", "loop":true, "spacingMeters":5, "limits":"Curbs", "carHalfWidthMeters", "nodes":[ { "s", "x", "y", "z", "heading", "curvature", "slope", "bank", "left", "right" } ] }` : `s` station (m) ; `x, y, z` axe du couloir (ISO, m) ; `heading` (rad, depuis +X, sens trigonométrique) ; `curvature` (1/m, + à gauche) ; `slope` (rad, + en montée) ; `bank` (rad, + quand le bord gauche est plus haut) ; `left`, `right` limites du couloir en décalage signé (+ à gauche, m), déjà rétrécies de la demi-largeur de voiture. Source : `DrivableCorridor` et `TrackLimits.Curbs`.

## `vehicle.json`

Specs utiles : `massKg` (pilote compris), `wheelbaseMeters`, `frontWeightFraction`, `cogHeightMeters`, `frontTrackMeters`, `rearTrackMeters`, `yawInertiaKgM2` (specs ou mesure), `steeringRatio`, `maxSteerWheelRad`, `brakeBiasFront`, `rollStiffnessFrontFraction` (specs, sinon 0,5), `wheelRadiusMeters`.

## `ident.json` (mesures sur le solveur, pneus à température de fonctionnement)

- `aero` : pour v ∈ {20, 30, 40, 50, 60, 70} m/s en ligne droite stabilisée : `downforceFrontN`, `downforceRearN`, `dragN`.
- `power` : `maxDriveForceN[v]` par pas de 2 m/s (accélération pleine, toutes vitesses engagées, traînée et roulement retranchés) ; `maxBrakeForceN[v]` idem au freinage maximal sans blocage.
- `skidpad` : pour v ∈ {15, 25, 35, 45, 55} m/s, rampe de braquage lente : échantillons par essieu `{ slipAngleRad, lateralForceN, normalLoadN }` (télémétrie du solveur).
- `longitudinal` : freinage et traction en ligne droite : échantillons par essieu `{ slipRatio, longitudinalForceN, normalLoadN }`.
- `ggv` : enveloppe de référence du solveur pour la validation : pour v ∈ {20, 35, 50, 65} m/s, `ayMaxMps2`, `axMaxMps2`, `axMinMps2`.

Précisions (prompt 02) : `ident.json` porte aussi `schemaVersion`, `warmup` (durée, températures des quatre pneus, `settled`, `reachedOptimal`) ; `power` porte `speedStepMps` (2) et deux tableaux indexés par tranche (valeur `k` = vitesse 2k m/s), forces des pneus sommées sur les quatre roues (freinage en valeur positive) ; `skidpad` : entrées `{ speedMps, peakLateralMps2, rampSeconds, front[], rear[] }`, virage à gauche, valeurs absolues, un échantillon par 0,1 s ; `longitudinal` : `{ traction:{front,rear}, braking:{front,rear} }`, un échantillon par 0,05 s ; `ggv` : `axMinMps2` négatif ; `curvature` est la variation de cap sur deux pas (négative sur un circuit horaire comme Sebring).
