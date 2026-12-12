# Prompt 11 — Ajouter les trains liés

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md).

- Ajouter l’essieu semi-rigide (deux coordonnées, tables à deux entrées, raideur de torsion de la poutre) et le pont rigide (pompage et roulis d’essieu, masse et inertie d’essieu, guidage Panhard, Watt ou quatre barres) selon la décision. Intégrer leur système 2×2 de la même façon que la roue non suspendue du pilote.
- Points de départ : `Suspension/AxleKinematics.cs` (~92–120), `Suspension/SuspensionKinematics.Solver.cs`, `VehicleSimulator.Suspension.cs` (~130–216), fixtures analytiques du Prompt 01.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler couplage gauche/droite, centre et braquage de roulis, anti-cabrage, énergie passive, symétrie et historique. Sortie : couverture analytique des deux trains liés avec signes et efforts vérifiés.
