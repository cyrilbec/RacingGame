# Prompt 02 — Format de ligne apprise, capacité commune et outil de génération

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-ligne.md](contrat-ligne.md) (§ 1 à 4).

- **Objectif.**
  - `LearnedLine`, `LearnedLineFile`, `LineStatus`, `LineOn` et `CreateDriver` (§ 2).
  - `DriverCapabilityProbe` déplacé dans `Race.Server` (§ 3).
  - Outil `--ai-lines` (§ 4).
  - Ce prompt ne génère pas les fichiers du contenu : c'est le prompt 03.
- **Fichiers de départ.**
  - `src/RacingGame.AI/OptimalTrajectory.cs` : modèle de sérialisation (`OptimalTrajectoryFile`, `OptimalTrajectoryJsonContext`, `ComputeSourceHash`).
  - `src/RacingGame.AI/TrackLimits.cs` (`TrackLimitsExtensions.ToCorridorOptions`) et `src/RacingGame.AI/OptimalLapSearch.cs` (`OptimalLapResult`, `OptimalLapOptions`).
  - `src/RacingGame.Race.Dedicated/DriverCapabilityProbe.cs` et `DedicatedServer.cs` (`Create`).
  - `tests/RacingGame.AI.Tests/Ia/TourOptimalScenarios.cs` (`VerifyUpToDate` : calcul de la signature).
  - `src/RacingGame.DevTools/DeterminismReportTool.cs` et `Program.cs`.
- **Tests.**
  - `tests/RacingGame.AI.Tests/Ia/LearnedLineTests.cs` :
    - aller-retour `Save` puis `Load` identique au bit près ;
    - `Check` rend chacun des cinq statuts sur un cas construit ;
    - `LineOn` rend le même nombre de nœuds que `NodeCount`.
  - Test de capacité commune (§ 3).
  - Test de déterminisme de l'outil (§ 4) : deux exécutions sur l'ovale donnent les mêmes octets.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only LearnedLine` ;
  - `-Only DriverCapabilityProbe` ;
  - `-Only AiLines` ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - Les tests passent.
  - `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-lines --stage sebring --vehicle porsche_992_gt3_cup --iterations 2` écrit un fichier lisible. Ce fichier d'essai est supprimé avant le commit.
  - Le compte rendu donne la durée de cet essai.
