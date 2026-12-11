# Prompt 02 — Étendre les architectures de train

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md).

- Appliquer les gabarits et l’état de train prévus par la décision pour les configurations non couvertes par le pilote. Séparer au besoin les implémentations de pose et de compliance, puis les trains liés. Réutiliser le contrat de pose et la voie de calcul d’effort.
- Points de départ : `Suspension/AxleKinematics.cs` (~92–120), `VehicleSimulator.Kinematics.cs` (~193–258), `VehicleSimulator.Suspension.cs` (~130–216).
- Garder intacts les scénarios et seuils du Prompt 01. Cibler pompage/roulis, anti-plongée/anti-cabrage, butées, symétrie, couplage et énergie passive. Sortie : couverture analytique par architecture avec signes et efforts vérifiés.
