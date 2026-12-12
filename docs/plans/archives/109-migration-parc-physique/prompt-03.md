# Prompt 03 — Étendre le contact humide et meuble

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md).

- Implémenter les écarts attestés sur eau, surfaces mixtes et sols meubles. Réutiliser les états de surface et lois prévues par la décision. Vérifier eau nulle, continuité jusqu’à portance hydrodynamique, restitution d’adhérence en sortie, couple de direction, enfoncement et dissipation.
- Points de départ : `VehicleSimulator.Water.cs` (~34–55), `VehicleSimulator.Advance` (~325–338), `VehicleSimulator.TireForces.cs`, appels à `Aquaplaning.Lift` et `StepSoil`.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler pluie, aquaplanage, contact, gomme et sols. Sortie : limites de chaque régime et conservation des régressions historiques.
