# Chantier « dégâts » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- Le solveur de caisse (`VehicleSimulator.Chassis.cs`, `SolveChassisVelocities`) calcule par contact l'impulsion normale et tangentielle, le bras de levier et la normale ; `linearWork` et `quadraticWork` donnent la variation d'énergie cinétique du collecteur (`ΔE = s·linearWork + ½·s²·quadraticWork`, `s` = facteur de plafonnement).
- Les pneus ne touchent pas les obstacles : seules les sphères de caisse (12 sur la Porsche) interrogent les barrières ; les sondes de carrosserie (`chassisGroundProbes`) remplacent les sphères pour le sol.
- Un événement audio `Impact` existe déjà (`PhysicsSession`, seuil 22 N·s sur `ChassisImpulseNewtonSeconds`).
- Déjà modélisés : pincement et carrossage par roue (`SteeringSpecs`, `VehicleSimulator.Steering.cs`), pression, usure et méplats des pneus, thermique eau/huile sans effet sur la puissance (`VehicleSystemsModel`), aéro par carte d'appui avec `coolingDrag` (Porsche : pas d'appendices séparés).
- Composants du solveur : `Physics/Simulation/*Model`, `internal sealed`, `Reset`, entrées explicites, 0 octet par pas.
- Rejeu : `ReplayHeader` + `ReplayFile.CurrentFormatVersion = 2` ; une seule version lue, sans migration (`docs/replay.md`).
- Pression des pneus recalculée à chaque pas depuis la température de carcasse (`TireSpatialState.cs`, gaz parfait, 0,5–5 bar).
- Contacts de caisse mesurés par `--chassis metrics` (`ChassisContactScenarios`) ; `VerifyEdgeGeometry`, cité par le README de Physics, n'existe pas.
- Seul circuit livré : `imola_2024`. Empreintes du solveur : neuf manœuvres dans `SolverFingerprintScenarios`.
- Le GLB de la Porsche est référencé par des chemins de nœuds (`Asset/COCKPIT_HR_185/...` pour le tableau de bord) : la séparation des pièces ne doit pas les casser.

## Décisions

- 2026-11-28 : pas d'éléments finis (incompatible avec 400 Hz–4 kHz, 0 allocation, déterminisme) ; caisse rigide + état de dégâts permanent qui modifie les grandeurs existantes.
- 2026-11-28 : écrasement par zone selon une loi énergie / effort de plateau avec seuil élastique ; la part tangentielle (frottement le long d'un mur) ne fait pas d'écrasement.
- 2026-11-28 : roue touchée détectée par l'impulsion des sphères de coin et la charge normale du pneu (pas de contact roue-obstacle dans le solveur).
- 2026-11-28 : Porsche comme véhicule de calibration (choix de l'utilisateur).
- 2026-11-28 : déformation visuelle par formes (morph targets glTF) par zone, pièces détachables en nœuds séparés ; préparation dans Blender via MCP (prompt 07).
- 2026-11-28 (mise à jour d'après le code) : rejeu en version 3, version 2 refusée (règle d'une seule version) au lieu d'une lecture en `Off` ; plan lancé après le merge du plan 08, qui déplace pincement, carrossage et direction dans `SuspensionKinematics` ; fuite de pneu par facteur de masse d'air.
- 2026-11-28 : modèles abaissés pour économiser des tokens (01 Haiku medium ; 03, 07, 08 Sonnet low ; 04, 06 Sonnet medium) ; seul le prompt 02 (ordre flottant au bit près dans le solveur) garde Sonnet high. L'escalade du skill couvre un échec.
- Hors périmètre : débris simulés, contact entre voitures (un seul véhicule), usure de boîte.

## Suite

- Mercedes-AMG GT3 : calibration de la section `damage` ajoutée au plan (prompt 10, décidée par l'utilisateur). Préparation 3D (formes `dmg_<zone>`) toujours après la clôture du plan.
