# Prompt 05 — Aides à la conduite : ABS et antipatinage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

Extraire `DriverAids` dans `DriverAidsModel`. `_tractionTorqueFraction`, `_absPressure` et les états de cycle ABS deviennent des propriétés en lecture. `VehicleSimulator.SteeringCues.cs` ne change que pour lire ces propriétés (modification minimale, en raison du plan 07). Utiliser les défauts de freinage introduits au prompt 02.
