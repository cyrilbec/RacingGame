# Prompt 05 — Adversaires dans la session

Modèle : Sonnet, thinking high (égalité au bit du solo, 0 allocation)

Contrats à lire : [contrat-adversaires.md](contrat-adversaires.md).

- **Objectif et périmètre** : section « Session » du contrat : `AdvancesTrackState`, `OpponentRequest`, solveurs adversaires, publication `OpponentState`, instantané de session étendu aux adversaires. Ni collisions (prompt 06), ni IA (prompt 07).
- **Fichiers de départ** :
  - `src/RacingGame.Physics/VehicleSimulator.cs` : `StepCore` l.177-190 ;
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` : `SimulationSetup` l.7-11 ;
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` l.10-52 ;
  - `src/RacingGame.Session/PhysicsSession.cs` : constructeur l.52-54, champs l.64-86, `AdvanceCore` l.190-248, `PublishedStep` l.10-16 ;
  - `src/RacingGame.Session/DriverObservation.cs` : `FromState` l.18 ;
  - `src/RacingGame.Physics.Headless/SolverFingerprintScenarios.cs` (empreinte de référence) et `SnapshotScenarios.cs`.
- **Contraintes :**
  - Sans adversaire, ordre des opérations et empreintes identiques.
  - Tableaux de taille `MaxOpponents` alloués à la composition.
- **Scénarios d'itération** : `RG_ONLY=adversaires|instantané|Empreinte du solveur|Session` ; fin de prompt : headless complet.
- **Critère de sortie** : scénarios verts ; µs par pas pour 0, 1, 5 et 15 adversaires dans « Acquis ».
