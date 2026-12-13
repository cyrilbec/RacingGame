# Contrat — une seule voie de calcul

Lu par les prompts 03, 04, 05, 06 et 09. Un prompt peut ajouter une ligne, pas en renommer.

## Invariant

- `fingerprints/solver-m1.json` inchangée au bit près après chacun des prompts 03 à 06 : contrôle `RG_ONLY="Empreinte du mode nouveau"`. Toute dérive = `Bloqué (dérive d'empreinte : <voiture>)`. `--update-fingerprints` interdit dans ces prompts.
- Zéro allocation dans `Step` ; aucune interface ni méthode virtuelle ajoutée dans le pas.
- Ordre des opérations flottantes inchangé : une expression déplacée garde ses opérandes, leur ordre et leurs types (`float` reste `float`, `double` reste `double`).

## Retrait de `ITireForceModel` (prompt 03)

Remplacements exacts, à l'endroit de chaque appel de `_tireForceModel` :

| Appel retiré | Expression qui le remplace |
|---|---|
| `_tireForceModel.LongitudinalSlope(profile, braking)` | `3f / BrushTireModel.LongitudinalSaturationSlip(profile, braking)` |
| `_tireForceModel.LateralSlope(profile)` | `3f / MathF.Tan(MathF.Max(profile.PeakSlipAngleRadians, 0.01f))` |
| `_tireForceModel.Evaluate(profile, slip, braking, sideSlip, slideSpeed)` | `BrushTireModel.Evaluate(profile, slip, braking, sideSlip, slideSpeed)` (le `BrushForce` rendu se lit directement : `.X`, `.Y`, `.Saturation`) |
| `_tireForceModel.TrailShape(s, e, f)` | `BrushTireModel.TrailShape(s, e, f)` |

Les deux premières deviennent deux méthodes `internal static` de `BrushTireModel` : `LongitudinalSlope(in SurfacePhysicsProfile, bool)` et `LateralSlope(in SurfacePhysicsProfile)`, corps identiques à ceux de `BrushTireForceModel`.

Retirés : `Contracts/ITireForceModel.cs` (`ITireForceModel`, `NormalizedTireForce`), `BrushTireForceModel.cs`, le champ `VehicleSimulator._tireForceModel`, le paramètre `SimulationSetup.TireForceModel` (`Contracts/IVehicleSimulation.cs`) et son affectation dans `VehicleSimulator.Contract.cs`, la mention dans le commentaire de `VehicleSimulator.State.cs`.

## Retrait de l'ancien mode (prompts 04 et 05)

- Chaque `if (_modelState is not null) { A } else { B }` devient `A` ; chaque `if (_modelState is null) { B }` disparaît ; `_modelState is not null && x` devient `x`. Les méthodes et champs qui ne servaient qu'à `B` sont supprimés (exemples : `UpdateTreadTwist`, adhérence statique de `ComputeTireForces`, Euler explicite de `StepRigidAxleWheel`).
- `_modelState` reste un champ de type `PhysicsModelState` non nul après `SetVehicleSpecs` : les accès `_modelState!` deviennent `_modelState`.
- Prompt 04 : `VehicleSimulator.TireForces`, `.TireLayers`, `.TireMath`. Prompt 05 : `.Suspension`, `.Kinematics`, `.SteeringCues`, `.MountCompliance`, `VehicleSimulator` (`Advance`, `ReleaseCarcass`), `.State` (`PreparePhysicsModelState`, `SaveState`, `LoadState`).
- La sauvegarde d'état (`SaveState`, `LoadState`) garde son format en mode `physicsModel` ; seul le chemin sans modèle disparaît.

## Modèle obligatoire (prompt 06)

- `VehicleSimulator.SetVehicleSpecs` : juste après le contrôle `specs.IsValid`, `specs.PhysicsModel is null` lève `ArgumentException("VehicleSpecs.PhysicsModel est obligatoire : l'ancien mode de calcul est retiré.", nameof(specs))`.
- Chargement d'un manifeste sans bloc `physicsModel` : erreur de validation `physicsModel : bloc obligatoire` (au point où `PhysicsModelParser.Parse` est appelé par la configuration du véhicule).
- Retirés : `fingerprints/solver.json`, `SolverFingerprintScenarios.Verify` et `HistoricalManifest`, `variants/*.historique.json`, la ligne de banc `RealtimeBench.Peloton` « tous du mode d'origine (référence de coût) ».
- Gardés sans changement : `PhysicsModelSignature.Legacy`, `PhysicsModelRevision.Historical`, la lecture des rejeux v3 et `OptimalTrajectoryFile.SignatureOf` (ils refusent d'anciens fichiers).
- `SolverRevision.Current` : inchangée (11). `PhysicsModelRevision.Current` : inchangée (6) jusqu'au prompt 08.
