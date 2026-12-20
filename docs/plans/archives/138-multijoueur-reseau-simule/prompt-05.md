# Prompt 05 — Historique du joueur et rollback immédiat

Modèle : Sonnet, thinking high (égalité au bit près)

Contrats à lire : [contrat-rollback.md](contrat-rollback.md) (sections 1 à 5 et 8, scénarios « Égalité » D = 3 et « Au présent » du § 9).

- **Objectif** : `PlayerHistory`, `ContactCorrection`, `RollbackBudget`, la copie fantôme et la re-simulation, la bascule ; le rollback immédiat dans le thread de simulation ; la correction au présent ; `InjectLateCorrection` et les compteurs. Le rollback étalé vient au prompt 06 : en attendant, une correction de D > `ImmediateMaxSteps` va au présent.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/VehicleSimulator.State.cs` (`SaveState`, `LoadState`, `StateSizeBytes`), `VehicleSimulator.ExternalContact.cs` (`ReadPendingContact`, `WritePendingContact`) ;
  - `src/RacingGame.Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup`), `PendingContactState.cs`, `DriverInputs.cs` ;
  - `src/RacingGame.Physics/Track/TrackRubberState.cs`, `TrackWaterState.cs` (`JournalOnThisThread`) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore`), `Hosting/SessionComposer.cs` (création du solveur) ;
  - `src/RacingGame.Harness/AdversairesScenarios.cs` (`ManeuverDriver`, `ConstantDriver`), `AiDriverScenarios.cs` (ovale).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/RollbackTests.cs` (égalité D = 3 à 1 000 et 2 000 Hz, au présent pour D = 400, 0 octet par pas pendant 20 rollbacks immédiats) ; `tests/RacingGame.Session.Tests/PlayerHistoryTests.cs` (lisibilité des entrées, `Capacity`).
- **Règles** :
  - sans conditions réseau, rien n'est composé : `CourseConforme`, `Determinisme`, `HoteReference` sans régénération ;
  - aucune allocation ni verrou dans le pas ; `PhysicsSession.cs` ≤ 500 lignes ;
  - ne pas modifier les scénarios ni leurs critères ; une égalité qui échoue = `Bloqué (échec : …)` avec le premier champ d'état différent.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Rollback` ;
  - `-Palier unit -Only PlayerHistory` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.