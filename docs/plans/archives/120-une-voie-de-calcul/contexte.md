# Chantier « Une seule voie de calcul » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage : [cadrage-refactorisation-composants-physiques.md](../etudes/cadrage-refactorisation-composants-physiques.md) (décidé, option B). Ce plan en est le premier des deux ; le plan des composants s'écrira après sa fusion.

## Faits établis (2026-12-13)

- Les quatre voitures ont un bloc `physicsModel` ; l'ancien mode ne sert plus qu'aux variantes `src/RacingGame.Physics.Headless/variants/*.historique.json` (`SolverFingerprintScenarios.HistoricalManifest`), au peloton « mode d'origine » de `RealtimeBench.Peloton` et aux scénarios qui construisent des `VehicleSpecs` sans modèle.
- 14 branches `_modelState` dans 9 partiels de `VehicleSimulator` (grep du 2026-12-13).
- `ITireForceModel` sert aussi en mode `physicsModel` : `LongitudinalSlope` et `LateralSlope` dans `ComputeTireForces` (raideurs, `stabilitySpeed`), `TrailShape` dans `StepTangent`. Son retrait passe donc par des appels statiques identiques au bit (contrat `contrat-voie-unique.md`).
- Le seul champ de `SimulationSetup` touché est `TireForceModel` ; hors physique, seuls les scénarios headless l'utilisent.
- `physicsModel.radialDampingNsPerM` et `physicsModel.unsprungMassKg` ne sont lus par aucun code du solveur ; `radialStiffnessNPerM` n'est lu que par `StepTangent` (empreinte). Les valeurs sont égales à `unsprungWheel` sur les quatre voitures, sauf l'amortissement de la Cup (1 300 et 1 400 contre 600, inertes). L'arbitrage de la Cup ne change donc aucun bit : 600 reste, marqué « estimation ».
- Carrossage : avec `physicsModel`, poussée et courbe ne s'appliquent sur aucune voiture. Les clés de `tires.frontModel`/`rearModel` (`camberThrustPerRad`, `camberGripOptimumRadians`, `camberGripLossPerRad2`) ne sont lues que par la branche historique de `ComputeTireForces` ; les clés de `physicsModel` sont absentes. `camberLoadShiftPerRad` (couches thermiques) et `staticCamberRadians` (géométrie) restent lues.
- Inerties : `_wheelInertiaKgM2` vaut 1,35 sur les quatre voitures (clé absente) ; `TireModelSettings.InertiaKgM2` vaut 1,55 et 1,75 (GT3 R, AMG), 1,71 et 1,86 (Cup), 1,05 et 1,46 (IndyCar).
- Clés « mortes » de `compounds[].compound` selon l'audit (`peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `staticGripMultiplier`, `longitudinalSlipStiffness`, `lateralRelaxationLengthMeters`, `tractionSlip.peakSlipRatio`) : une exploration les trouve encore lues par les profils de surface, en partie par des calculs communs aux deux modes. Le prompt 07 tranche par une épreuve de perturbation, sans supposer.
- `docs/replay.md` : `SolverRevision` suit `solver.json` ; `PhysicsModelRevision` (6) suit `solver-m1.json`.

## Décisions

- 2026-12-13 — Découpage : bit-exact d'abord (02 à 07), seul changement de comportement au prompt 08 (carrossage), pour que la preuve « empreinte inchangée » couvre tout le reste.
- 2026-12-13 — Carrossage (utilisateur) : migré et activé dans ce plan, valeurs reprises telles quelles, `PhysicsModelRevision` 6 → 7. L'AMG, sans valeur, reçoit celles de la GT3 R, marquées « estimation » (même catégorie, même gabarit de pneu) : décision de rédaction, à signaler.
- 2026-12-13 — Inertie de roue (utilisateur) : reportée au plan des composants (différentiel) ; l'écart est documenté en finalisation, aucune valeur ne change.
- 2026-12-13 — `SolverRevision` : non incrémentée. Le retrait de l'ancien mode ne change aucun bit du mode `physicsModel`, et un rejeu de signature `legacy` est déjà refusé par `ReplayCompatibility.Check`. La révision reste figée et `docs/replay.md` le dit (question ouverte de la fiche).
- 2026-12-13 — Analyseurs RG2003 à RG2008 : hors de ce plan, premier prompt du plan des composants (question ouverte de la fiche, valeur par défaut).
- 2026-12-13 — Inventaire des scénarios de l'ancien mode : par épreuve (le solveur refuse temporairement un `VehicleSpecs` sans modèle, la suite complète donne la liste), pas par grep. D'où la suite complète demandée aux prompts 01, 06 et 10, exception notée dans l'index.
- 2026-12-13 — `PhysicsModelSignature.Legacy` et la lecture des fichiers v3 restent : ils servent à refuser proprement d'anciens rejeux et trajectoires (`OptimalTrajectoryFile.SignatureOf`).

## Pré-mortem de la fiche, repris

| Cause | Où elle est traitée |
|---|---|
| Dérive de bits | `Empreinte du mode nouveau` à chaque prompt 02 à 07, `--update-fingerprints` interdit sauf au 08 |
| Coût du pas | Banc par voiture au 01 et au 09, banc temps réel 1 000 et 2 000 Hz au 09 |
| Couverture perdue | Inventaire du 01 (`contrat-inventaire.md`), nombre de contrôles avant et après au 06 |
| Ressenti modifié | Essai en jeu en finalisation : Porsche GT3 R à Imola, IndyCar ; seul le carrossage doit se sentir |
| Conflit avec un autre plan | Le plan 117 touche `content/**/*.json` en phase 2 : ne pas lancer les prompts 07 et 08 pendant sa phase 2 |
