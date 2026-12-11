# Prompt 02 — Figer la décision et les contrats

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- Rapprocher les mesures du Prompt 01 et la réponse au prompt de conception `docs/todo/evolution-modele-global.md`, dans `docs/plans/etudes/migration-physique/conception.md`. Si cette réponse ou les cotes/essais décisifs manquent, obtenir les entrées, consigner le blocage et suspendre le passage au pilote.
- Comparer extension minimale, nouveau couple et référence des modèles Chrono selon fidélité, données disponibles, temps réel et réversibilité. Présenter les écarts et faire trancher par l’utilisateur la solution et les décisions listées au contrat avant de figer les contrats.
- Points de départ : `VehicleSimulator.Advance` (~199), `VehicleSimulator.Suspension.cs`, `VehicleSimulator.TireForces.cs`, `VehicleConfiguration.ToVehicleSpecs` (~155), `SolverRevision` et `Session/Replay/ReplayHeader.cs` (~35).
- Sortie : décision et contrats du dossier d’étude avec tests et preuves de seuils. Répartir au besoin un prompt dépendant en tâches bornées. Joindre les contrats correspondants aux prompts 108/109 avant de les lancer.
