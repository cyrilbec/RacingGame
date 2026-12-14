# Cadrage : refactorisation des composants physiques

**Statut** : décidé (B : composants dans `Components/<Domaine>/`, `ITireForceModel` retiré) ; premier plan fait (120), second plan fait (121)
**Date** : 2026-12-13

Source du constat : [audit-physique-modulaire.md](audit-physique-modulaire.md) (étapes 1 à 3 de sa feuille de route). Cette fiche ne le recopie pas.

## Symptôme

- Ajouter un modèle (troisième ressort, différentiel Rally2, chaîne hydraulique de frein) oblige à modifier `VehicleSimulator` et ses tests `_modelState is null`.
- Lisibilité et revue : 28 fichiers partiels, environ 4 000 lignes et 89 champs privés ; on ne sait pas qui lit et écrit quoi.
- Données dispersées : un pneu se décrit dans cinq blocs JSON ; des clés mortes passent sans erreur ; deux inerties de roue coexistent.
- Pneu non remplaçable : `ITireForceModel` ne couvre plus la loi utilisée par les quatre voitures.

## Réussi si

- Scénario / mesure : `fingerprints/solver-m1.json` inchangée au bit près à chaque prompt d'extraction ; `solver.json` (ancien mode) retirée une seule fois, au retrait de l'ancien mode. Puis un **composant témoin**, le pont bloqué (*spool*), s'ajoute en un fichier et une valeur d'énumération, sans aucune ligne modifiée dans `VehicleSimulator*.cs` (contrôlé par le diff du prompt), avec un scénario analytique : vitesses des deux roues égales, couple réparti selon les efforts au sol.
- Essai en jeu : Porsche 992 GT3 R à Imola, puis IndyCar : aucune différence ressentie, ni en conduite ni au volant.

## Priorité et hors périmètre

- Priorité : égalité au bit > coût du pas > durée du chantier.
- Hors périmètre : gabarits JSON et fusion `template` + `overrides` (étape 4 de l'audit), suspension générique ([cadrage-suspension-generique.md](cadrage-suspension-generique.md)), nouveaux modèles par catégorie (troisième ressort, Rally2, chaîne de frein, carte de couple à charge partielle), tout changement de comportement physique autre que l'arbitrage du radial de la 992 Cup (ci-dessous).

## Contraintes dures

- Zéro allocation dans le pas ; ni interface ni méthode virtuelle appelée dans `Step` ; variante choisie par énumération fermée et `switch` vers des classes `static` (forme de `RampLimitedSlip`).
- Banc de coût obligatoire (`Bench/CostBench.cs`, `RealtimeBench.cs`) avant et après chaque extraction ; fréquences temps réel par défaut tenues.
- Conséquences acceptées : les rejeux de signature `legacy` sont refusés par `ReplayCompatibility.Check` ; `ITireForceModel` et `SimulationSetup.TireForceModel` sont retirés sans dépréciation (aucun client ni l'hôte ne les utilisent).
- Ordre : le plan ne s'écrit qu'après la fusion du plan 119, qui modifie `StepTangent`, `PhysicsModelState` et `TangentDynamics`. Pendant son exécution, aucun autre plan physique ne tourne.

## État existant (fichiers et symboles, sans numéros de ligne ; repris par /write-plan)

**Ancien mode.** Branches `_modelState is null` dans 11 partiels :
- `VehicleSimulator.Suspension` : `ComputeSuspensionForce`, `TransferWheelForces`, `StepRigidAxleWheel` (Euler explicite contre implicite) ;
- `VehicleSimulator.Kinematics` : `TransferKinematicWheelForces` ;
- `VehicleSimulator.TireForces` : `ComputeTireForces`, avec la brosse historique, `UpdateTreadTwist` et l'adhérence statique ;
- `VehicleSimulator.SteeringCues` : `BuildSteeringOutput`, couple par moments de pivot contre `SteeringDynamics.ColumnTorque` ;
- `VehicleSimulator.MountCompliance` : `BeginMountCompliance`, `MountSetbackOffset` ;
- `VehicleSimulator.TireLayers` : `SetTireAmbient`, `SetTireSubRatePhase`, `ResetTireLayers`, `StepTireSubRate` ;
- `VehicleSimulator.TireMath` : `CoolTireTemperature` ;
- `VehicleSimulator` : `Advance`, `ReleaseCarcass` ;
- `VehicleSimulator.State` : `PreparePhysicsModelState`, `SaveState`, `LoadState`.

Scénarios sur l'ancien mode : `SimulationFaultScenarios` (`PhysicsModel = null`), `ParcGrilleMixte`, `ParcAmg` (`HistoricalManifest`), `PhysiqueModeleScenarios.Chargement`, `TireBrushScenarios`, `HandlingBench.Limit`. Empreintes : `SolverFingerprintScenarios.Verify` produit `solver.json` à partir des manifestes sans `physicsModel` ; `VerifyNewModel` produit `solver-m1.json`. Rejeu : `ReplayHeader` (`PhysicsModelSignature.Legacy`), `ReplayFile` (version < 4 = legacy), `ReplayCompatibility.Check`.

**`ITireForceModel`.** Contrat `Contracts/ITireForceModel.cs`, défaut `BrushTireForceModel`, injecté par `SimulationSetup.TireForceModel` puis `VehicleSimulator.Contract`. Appelé par `VehicleSimulator.TireForces` (`Evaluate`, pentes, `TrailShape`) et `VehicleSimulator.TangentForces` (`TrailShape` seulement). Utilisé hors solveur uniquement par le projet headless :
- `TireForceModelScenarios` (`CountingModel`) ;
- `SimulationFaultScenarios` (`NanModel`) ;
- `FrontiereClientSessions` ;
- `PhysiqueModeleScenarios.Bancs` ;
- `TireBrushScenarios` ;
- `HandlingBench.Limit`.

**Pneu (mode `physicsModel`).**
- Chaîne d'appel : `Advance` (boucle par roue) → `ComputeTireForces` → `StepTangent` → `TangentDynamics.Step`, `CamberMu`, `CamberThrust`, `NominalTrail`, `TorsionStep` ; `TangentResult` est privé.
- État : `PhysicsModelState` (`CarcassDeflectionMeters`, `CarcassTwistRadians`, couches thermiques, accumulateurs, phase de sous-cadence) ; `_tireSpatial`, `_tireFlatSpot`, `_tireContamination`, `_tireTempC`, `_tireSaturation`, `_effectiveSlip*` dans `VehicleSimulator`.
- Sous-cadence de 4 ms : `StepTireSubRate` → `TireSpatialState.IntegrateLayers`, `TireAccumulator.DrainFlatSpot`.
- Liste fermée : `PhysicsModelParser.Derived` et `RejectKeys`. Les clés mortes de `physics.tires.compounds` sont validées par `VehicleConfiguration.Validation` et `VehicleConfiguration.Specs` sans être lues.

**Différentiels et freins.**
- `VehicleSimulator.WheelDrive` : `DistributeWheelTorque` (délégué `WheelTorqueDistributor`) et `PredictNextWheelSpeeds` (délégué `WheelSpeedPredictor`), passés au constructeur de `PowertrainModel` ; `GetLeftWheelTorque`, `GetCenterDifferentialFrontTorque` (seulement si `frontDriveShare == 0.5`), `ComputeCenterLock`, `LimitDifferentialTransfer`.
- Constantes sans nom : 0,3 (autobloquant hors `RampLsd`), 0,25 (central), 0,4 (visqueux), 0,03 et 0,2 (`ComputeCenterLock`).
- `Drivetrain` : `Awd`, `Fwd`, `Rwd` ; part avant 1, 0 ou 0,5, ou 1 au-delà du seuil de frein à main (`CenterDiffHandbrakeThreshold`).
- Freins : `GetWheelBrakeTorque` (dans `VehicleSimulator.DriverAids`) = pédale × `MaxBrakeTorque` × `AbsPressure`, plus frein à main 2 400 N·m en dur, sans ABS ni thermique. `BrakeThermal` est statique pur. Repli sans bloc thermique codé dans le cœur ; état `_brakeDiscTempC`.
- Inerties : `_wheelInertiaKgM2` (défaut 1,35) sert au différentiel, à `StepDrivetrain` et à `TireMath` ; `TireModelSettings.InertiaKgM2` sert à `PredictWheelSpeed`, `UpdateWheelRotation` et à la chaleur de freinage.

**Suspension et direction.**
- `ComputeSuspensionForce` : `AxleSuspensionSpecs.GetSpringForce` + `GetDamperCoefficient` + `AntiRollRateNPerMeter`.
- Variantes choisies par `GetUnsprungWheel`, `_hasKinematics` et `KinematicsOf` (`ComputeKinematicSuspensionForce`, `LimitKinematicTravel`), et par `RigidAxleOf` (`LinkedAxle.LimitTwist`).
- Champs : `_suspensionCompression`, `_wheelAxialSpeeds`, `_rigidStiffness`, `_rigidDamping`.
- Direction : `GetFrontWheelSteering`, `UpdateSteeringTorque` (`_steeringOutput`) ; `MountComplianceDynamics`.
- Source réelle du radial : `unsprungWheel` (`SampleWheel`, `TransferWheelForces`). `physicsModel.radialStiffnessNPerM` sert à l'empreinte dans `StepTangent`.

**Composants existants.** `PowertrainModel`, `GearboxModel`, `DriverAidsModel`, `AerodynamicsModel`, `VehicleSystemsModel`, `TireContaminationModel`, `TireEmissionModel`, `DamageModel` : tous `internal sealed` dans `Simulation/`, espace de noms `RacingGame.Physics`, avec `Save`/`Load` (`StateWriter`, `StateReader`).

**Garde-fous.**
- Règle « Solveur » de `docs/ARCHITECTURE.md`.
- `PhysicsDirectionAnalyzer` :
  - RG2003 et RG2004 : sens solveur ↔ présentation, par espaces de noms `RacingGame.Physics`, `.Contracts`, `.Track`, `.Threading` ;
  - RG2005 : un composant est un type de premier niveau non public, suffixe `Model`, d'espace de noms exactement `RacingGame.Physics` (`Root`) ; il ne référence pas `VehicleSimulator` ; au moins 5 composants.
- `SourceTextAnalyzer` (RG2007, RG2008) : préfixes de chemin `Simulation/` et `VehicleSimulator`.
- `DeterminismAnalyzer` (RG2009) et `SimpleRulesAnalyzer` (RG2001, RG2002, RG2006) : pas de dépendance au dossier connue.
- `ArchitectureScenarios` ne contrôle pas les dossiers de `RacingGame.Physics`.
- Allocation : `RealtimeAllocationScenarios`, `ProofInvarianceScenarios.AllocationMeasureUnderCollections`.
- État : `ISimulationStateStore` (taille fixe), `DeepStateComparer` (`SnapshotScenarios`).

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Nettoyage seul (ancien mode, données, constantes nommées) | Partiel : le pont bloqué toucherait `VehicleSimulator.WheelDrive` | ~4, surtout Haiku | Faible | Oui : ne remplit pas « réussi si » |
| B. `Components/<Domaine>/`, sous-espaces de noms par domaine | Complet | ~14 en deux plans, majorité Sonnet, plus les analyseurs | Moyen : RG2003 à RG2005, RG2007 et RG2008 à adapter | **Retenue** |
| C. `Simulation/<Domaine>/`, espace de noms `RacingGame.Physics` | Complet | ~13 en deux plans, analyseurs inchangés | Faible | Non, écartée par choix de l'utilisateur (lisibilité de l'arborescence) |

## Option retenue et pourquoi

**B**, choisie par l'utilisateur, pour une arborescence et des espaces de noms qui disent le domaine. Elle se déroule en deux plans successifs :

1. **Une seule voie de calcul.**
   - Mesure de référence.
   - Conversion des scénarios de l'ancien mode au mode `physicsModel` ; aucun scénario supprimé sans être listé.
   - Retrait des branches `_modelState is null`, de l'adhérence statique, d'`ITireForceModel`, de `SimulationSetup.TireForceModel` et de `BrushTireForceModel`.
   - Retrait de `solver.json` et de `SolverFingerprintScenarios.Verify`.
   - Nettoyage des données : clés mortes refusées dans `physics.tires.compounds`, un seul bloc de carrossage, `unsprungWheel` seule source du radial et de la masse non suspendue (`physicsModel.unsprungMassKg` et `radialDampingNsPerM` retirés ou refusés s'ils divergent), une seule inertie de roue. Le plan 119 a abandonné l'arbitrage de la 992 Cup (amortissement radial 1 300 et 1 400 contre 600 N·s/m) : il se fait ici, avec une valeur sourcée ou, à défaut, 600 (la valeur lue aujourd'hui par le solveur), marquée « estimation », en le signalant comme changement de comportement de cette voiture.
2. **Composants.**
   - Analyseurs adaptés d'abord : RG2005 reconnaît `RacingGame.Physics.Components.*` ; RG2003 et RG2004 classent ces espaces de noms dans le solveur ; RG2007 et RG2008 couvrent `Components/`.
   - Puis extraction, sans changer un bit, dans l'ordre : différentiel (constantes nommées), frein (frein à main paramétré, valeur par défaut 2 400 N·m), pneu (`TangentDynamics` et l'état pneu), éléments de force de suspension, direction.
   - Les composants existants de `Simulation/` rejoignent `Components/<Domaine>/` dans le même plan, pour ne garder qu'un seul rangement.
   - Enfin, le pont bloqué témoin.
   - `VehicleSimulator` ne garde que l'ordre des étapes, le châssis, le transfert des efforts et la publication ; un composant reçoit ses entrées et ne lit pas les champs d'un autre.

## Mesures préalables (premier prompt du premier plan)

- Lignes et champs privés de `VehicleSimulator*.cs`, nombre de branches `_modelState`.
- Coût moyen et au 99e centile d'un `Step` par voiture (`CostBench`) et banc temps réel à 1 000 et 2 000 Hz.
- Liste des scénarios qui utilisent l'ancien mode ou `ITireForceModel`, avec leur sort prévu (converti, réécrit, supprimé).

## Pré-mortem : causes et contre-mesures

| Cause d'échec | Contre-mesure |
|---|---|
| Dérive de bits lors d'une extraction (ordre des opérations, `float` et `double`) | `RG_ONLY="Empreinte"` à chaque prompt : toute dérive = `Bloqué`, jamais `--update-fingerprints` dans le plan des composants |
| Coût du pas en hausse (copies de structures, inlining perdu) | Banc avant et après chaque prompt d'extraction ; passage par `in` ; seuil d'arrêt : +3 % sur la moyenne ou le 99e centile |
| Analyseurs réécrits devenus permissifs (RG2005 inopérant) | Cas fautifs volontaires dans les scénarios d'analyseurs (composant qui lit `VehicleSimulator`, composant d'un domaine qui lit un autre) ; minimum de composants relevé au nombre réel |
| Couverture perdue avec l'ancien mode | Inventaire du prompt 01 ; nombre de scénarios avant et après dans le compte rendu ; tout scénario supprimé justifié |
| État sauvegardé déplacé entre composants | `Save` et `Load` symétriques, `SnapshotScenarios` ; un scénario qui fige la taille en octets est la seule valeur réajustable, signalée |
| Composants encore couplés par `VehicleSimulator` | Témoin final : diff vide sur `VehicleSimulator*.cs` ; RG2005 étendu aux références entre domaines |
| Conflit avec un autre plan physique | Plan écrit après la fusion du 119 ; aucun plan physique en parallèle |
| Ressenti modifié sans que les empreintes le voient (client, FFB) | Essai en jeu en finalisation de chaque plan (Porsche à Imola, IndyCar) |

## Questions ouvertes

- `SolverRevision.Current` : faut-il l'incrémenter au retrait de l'ancien mode ? Tranché au premier plan (120) : non, `SolverRevision.Current` reste à 11 ; seule `solver.json` a disparu, `PhysicsModelRevision` est inchangée.
- Analyseurs : les adapter dans le premier prompt du plan des composants, ou dans un petit plan séparé ? Tranché : dans le premier prompt du plan des composants.

Suivi : le premier plan (120, « Une seule voie de calcul ») est fait ; le plan des composants est fait (121, archivé dans `docs/plans/archives/`) ; l’inertie de roue reste à deux valeurs. Correction : RG2008 ne lit que les clients Godot et Frontend, pas `RacingGame.Physics` ; seul RG2007 est à adapter.
