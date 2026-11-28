# Prompt 03 — Systèmes du véhicule : carburant, thermique, trappe

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

Extraire `Fuel` et `Systems` (carburant, températures d'eau et d'huile, trappe de carburant, `_pitCap`) dans un composant `VehicleSystemsModel`. `_fuelKg` devient une propriété du composant. Les lectures depuis `Engine` et le cœur passent par ses propriétés. Point de vigilance : `_steeringReferenceCompression` (direction) et `_localWheelOffsets` (cœur) sont lus par `Fuel` : les passer en paramètre, ne pas les déplacer.
