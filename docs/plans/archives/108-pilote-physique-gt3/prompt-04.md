# Prompt 04 — Intégrer les efforts tangentiels

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md).

- Brancher la loi du contrat pour les forces combinées, le carrossage, la sensibilité à la charge, le post-pic et le transitoire jusqu’à l’arrêt. Appliquer le contrat de compliance sans doubler une dérive ni réévaluer les efforts en boucle non bornée.
- Points de départ : `VehicleSimulator.TireForces.cs` (`ComputeTireForces`, ~25–224), `VehicleSimulator.TireMath.cs`, `VehicleSimulator.Tires.cs`, `ITireForceModel`, `BrushTireForceModel`.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler arrêt, glissement combiné, carcasse, carrossage et historique. Sortie : équilibre en pente, limite d’adhérence et signes vérifiés.
