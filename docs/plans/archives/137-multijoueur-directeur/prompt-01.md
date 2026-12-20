# Prompt 01 — Mesures 4 et 5

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- **Objectif** : mesurer le coût du rollback (mesure 4) et outiller le déterminisme entre machines (mesure 5), puis consigner les résultats dans la fiche de cadrage. Aucun changement du solveur, de la session ni du serveur.
- **Fichiers de départ** :
  - `tests/RacingGame.Bench/Mesures/ReplayHybrideTailleBench.cs` et `ParcGrilleMixte.ComposePack` (modèle de composition et de mesure) ;
  - `tests/RacingGame.Bench/Ports/ControlsCockpitTests.cs` et `Banc.Run` (modèle de port) ;
  - `src/RacingGame.Physics/VehicleSimulator.State.cs` (`SaveState`, `LoadState`, `StateSizeBytes`) ; `PhysicsSession.SaveState`, `LoadState` ;
  - `src/RacingGame.Harness/SolverFingerprintScenarios.cs`, `src/RacingGame.Harness/References/Courses/SessionCourses.cs`, `TourOptimalScenarios` ;
  - le point d'entrée de `RacingGame.DevTools` (commandes `--ai-lap`, `--car-laps`) ;
  - `docs/plans/etudes/cadrage-multijoueur-unifie.md`, section « Mesures préalables ».
- **Règles** : aucune allocation dans les boucles mesurées (contrôle bloquant) ; une valeur propre à la machine sur une ligne `~` ; vérifier `SESSIONNAME` avant le banc (session `Console` exigée, sinon le dire).
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier bench -Only RollbackCout`, une fois, machine au repos ;
  - `dotnet run --project src/RacingGame.DevTools -- --determinism-report docs/mesures/determinisme-windows-x64.txt`, deux fois : les deux rapports doivent être identiques ;
  - `-Palier reference -Only Determinisme` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** :
  - les chiffres de la mesure 4 (c, Dimm à 1 000 et 2 000 Hz, k(100), k(150), tailles d'état, temps de sauvegarde et de restauration) sont dans la fiche et dans le compte rendu ;
  - le rapport Windows est commité, deux exécutions identiques ; la fiche indique que Linux reste à mesurer, avec la commande ;
  - les tests ci-dessus passent.
