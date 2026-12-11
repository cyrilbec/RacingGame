# Prompt 02 — Brancher le modèle par manifeste

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-pilote.md](contrat-pilote.md), [C1](../../etudes/migration-physique/contrat-chargement.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md).

- Installer le choix versionné à la composition avec les règles d’erreur et de compatibilité de la décision. Préparer l’état au chargement et au Reset. Vérifier ancien, nouveau, invalide et grille mixte avant le branchement des calculs.
- Points de départ : `VehicleConfigLoader.LoadPackage` (~35), `VehicleConfiguration.ToVehicleSpecs` (~155), `PhysicsJsonContext.Vehicle`, `content/vehicles/vehicle.schema.json`, `tools/content/validate_vehicle_schema.py`, `SolverRevision`, `Session/Replay/ReplayHeader.cs` (~35).
- Garder intacts les scénarios et seuils du Prompt 01. Cibler chargement, architecture, rejeu, empreintes et Reset. Sortie : capacité de sélectionner chaque mode et démonstration de la compatibilité historique selon le contrat.
