# Prompt 05 — Coupler la direction mécanique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md).

- Projeter les efforts du pilote à la crémaillère selon le contrat. Vérifier Mz, bras mécanique, assistance et couple de rappel au miroir. Réutiliser la filière existante de publication du FFB et sa cadence.
- Points de départ : `VehicleSimulator.Advance` (~431–455), `SteeringCues.BuildSteeringOutput` (~12), `VehicleSimulator.Kinematics.cs` (`RackMoment`, ~114), scénarios `FfbPhysics`, `FfbPurity`, `SteeringRack`, `FfbStickSlip`.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler direction, pureté et cadre de contact. Sortie : preuve de travail virtuel et absence de contribution de présentation.
