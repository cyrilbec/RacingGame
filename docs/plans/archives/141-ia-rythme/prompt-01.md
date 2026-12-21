# Prompt 01 — Mesure du rythme et relais sur le modèle des adversaires

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ligne.md](contrat-ligne.md) (§ 1 et 6).

- **Objectif.**
  - Livrer `LapRunOptions.OpponentModel`, `LapSimulation.RunStint` et `StintRun` (§ 1).
  - Livrer un outil de mesure `--ai-rhythm-report <fichier.md>` dans `src/RacingGame.DevTools/AiRhythmReportTool.cs`, sur le modèle de `DeterminismReportTool`.
  - Écrire le rapport `docs/mesures/ia-rythme-sebring.md`.
- **Mesures** : les 7 du § 6 du contrat, dans l'ordre.
- **Fichiers de départ.**
  - `src/RacingGame.AI/LapSimulation.cs` (`LapRunOptions`, `LapSimulation.Run`) et `src/RacingGame.AI/OptimalLapSearch.cs` (`OptimalLapOptions`, `OptimalLapResult`).
  - `src/RacingGame.Session/Hosting/RaceComposition.cs` (réglages du solveur des adversaires) et `src/RacingGame.Session/OpponentScheduler.cs`.
  - `src/RacingGame.Harness/AiDriverScenarios.cs` (`CapabilityOf`, chargement de Sebring).
  - `src/RacingGame.DevTools/DeterminismReportTool.cs` et `Program.cs`.
- **Tests.**
  - Dans `tests/RacingGame.AI.Tests` : `RunStint` sur `SyntheticStage.Oval()` avec 1 tour d'échauffement et 2 tours lancés. Il doit rendre 2 tours, chacun à ±0,5 % du tour rendu par `LapSimulation.Run` avec le même pilote.
  - `OpponentModel = false` laisse `Run` identique au bit près : `-Only AiOptimalReplay` et `-Only TourOptimal` passent inchangés.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only LapSimulation` ;
  - `-Only AiOptimalReplay` ;
  - `-Palier unit,architecture`.
  - Puis `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-rhythm-report docs/mesures/ia-rythme-sebring.md`, en arrière-plan s'il est long.
- **Porte.** Si la recherche ne rend aucun tour valide à Sebring avec le modèle des adversaires, le prompt est `Bloqué (échec : aucun tour appris valide à Sebring)`, avec les chiffres mesurés.
- **Critère de sortie.** Rapport écrit et commité avec le code. Les Acquis proposés donnent :
  - le tour de l'IA actuelle ;
  - le tour appris et la durée de la recherche ;
  - le résultat des 10 tours sur chaque modèle ;
  - S ;
  - le coût du repli ;
  - le tour sous la pluie ;
  - la raison de l'exclusion de Sebring.
