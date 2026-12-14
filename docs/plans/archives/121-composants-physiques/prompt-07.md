# Prompt 07 — Suspension et direction : `SuspensionForceModel`, `SteeringModel`

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-suspension-direction.md](contrat-suspension-direction.md), [contrat-extraction.md](contrat-extraction.md), [contrat-caracterisation.md](contrat-caracterisation.md).

- Objectif : l'effort des éléments de suspension, la géométrie de la roue directrice et le couple de colonne sortent de `VehicleSimulator`, sans changer un bit. L'intégration des roues (`TransferWheelForces`, `StepRigidAxleWheel`, `TransferKinematicWheelForces`) reste dans le solveur.
- Fichiers de départ : `src/RacingGame.Physics/VehicleSimulator.Suspension.cs` (`ComputeSuspensionForce`), `src/RacingGame.Physics/VehicleSimulator.Kinematics.cs` (`ComputeKinematicSuspensionForce`), `src/RacingGame.Physics/VehicleSimulator.Steering.cs` (`GetFrontWheelSteering`, `UpdateSteeringTorque`, `WheelSteering`, `FrontPivot`), `src/RacingGame.Physics/VehicleSimulator.SteeringCues.cs` (`BuildSteeringOutput`), `src/RacingGame.Physics/Components/Steering/SteeringDynamics.cs`. Le sous-agent ne cherche rien d'autre.
- Signatures, types déplacés et rôle de chaque aiguillage : [contrat-suspension-direction.md](contrat-suspension-direction.md).
- Branches « non couvertes » du contrat de caractérisation : code déplacé tel quel, ligne à ligne.
- Scénarios d'itération : `RG_ONLY="Empreinte du mode nouveau|caractérisation des composants|cinématique de suspension|direction IndyCar|partition exacte du couple|contrat du solveur natif|contrôles : suspension|zéro allocation|instantané|composant"` ; banc avant et après.
- Critère de sortie : empreintes inchangées ; coût dans le seuil ; `MinimumComponents` relevé de 2 ; `ComputeSuspensionForce` ne contient plus de formule de ressort. Acquis : signatures finales, coûts avant/après.
