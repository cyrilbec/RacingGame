# Prompt 03 — Intégrer la verticale et l’assiette

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md).

- Implémenter le contrat vertical du pilote et son ordre du pas : pose, géométrie de contact, masse de roue, suspension, réaction du châssis et hauteurs d’aéro. Réutiliser les éléments déclarés dans la décision. Tester les deux fréquences, la perte/reprise de contact et le bilan d’énergie passif.
- Points de départ : `VehicleSimulator.Advance` (~199), `VehicleSimulator.Suspension.cs` (`SampleWheel` ~72, `IntegrateSuspensionTravel` ~216), `VehicleSimulator.Kinematics.cs` (~193–258), `AxleKinematics.TravelForce` (~109).
- Garder intacts les scénarios et seuils du Prompt 01. Cibler verticale, aéro, historique et vibreur. Sortie : sous-pas vertical vérifié et empreintes historiques conservées.
