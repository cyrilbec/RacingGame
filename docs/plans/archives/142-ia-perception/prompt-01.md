# Prompt 01 — Mesure de référence : course de 16 IA, contacts et pertes de contrôle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md) (§ 1 à 3).

- **Objectif.**
  - Écrire les briques de course de `IaCourseScenarios` (§ 1) : grille de 16 IA et du joueur, mesure des épisodes de contact, des pertes, des voitures immobilisées, de la fenêtre du premier virage, du rythme et de l'empreinte des poses.
  - Écrire `IaCourseTests` avec C1, C2 et C4 (§ 2). C1 et C2 échouent peut-être tant que la perception manque : c'est attendu, le noter dans le compte rendu.
  - Livrer l'outil `--ai-race-report <fichier.md>` (`src/RacingGame.DevTools/AiRaceReportTool.cs`, sur le modèle de `AiRhythmReportTool`).
  - Mesurer la référence avec les IA du plan 141 et fixer les seuils du § 3 de `contrat-scenarios.md`, selon ses formules.
- **Mesures**, dans l'ordre, écrites dans `docs/mesures/ia-perception-reference.md` :
  1. `T_seul` (4 relais seuls) ;
  2. la fenêtre `W` (§ 1) ;
  3. 16 IA et le joueur, 5 tours, graines 1 et 2 : durée réelle, `ContactEpisodes` (avec la date de chaque épisode), `Losses`, `Stopped`, `LapMedian` ;
  4. fenêtre du premier virage, graines 1 à 4 ;
  5. `PoseFingerprint` : 8 IA et le joueur sur `SyntheticStage.Oval()`, 1 tour, graine 1 (valeur à recopier telle quelle dans C5 au prompt 05) ;
  6. coût actuel des dispositions « course » de `AdversairesScenarios.CircuitLoad` à 1 000 et 2 000 Hz (lignes `~ CIRCUIT course`), par `./tools/test.ps1 -Palier bench -Only RealtimeAdversaire`, en arrière-plan, machine au repos.
- **Fichiers de départ.**
  - `src/RacingGame.Harness/PelotonScenarios.cs` (`Run` : composition, empreinte des poses, tours) et `AdversairesScenarios.cs` (`CircuitLoad`, disposition « course », `RoadPose`).
  - `src/RacingGame.Harness/IaRythmeScenarios.cs` (`Load`, `Stint`, `CreateDriver`).
  - `src/RacingGame.Session/Hosting/GridSpawns.cs` (`Behind`).
  - `src/RacingGame.Race.Server/AiRoster.cs` (`Factory`) et `AiLineSource.cs` ; `tests/RacingGame.Race.Tests/AiRosterTests.cs` (`ComposeGrid`, montage d'une session avec une grille d'IA).
  - `src/RacingGame.Session/PhysicsSession.cs` (`CarContactCount`, `CurrentRace`) ; `src/RacingGame.DevTools/AiRhythmReportTool.cs` et `Program.cs`.
- **Règles.** Aucun code de production ne change. Lancer les courses longues en arrière-plan, une à la fois. Sans `Tactics` ni `avoidance` : ils n'existent pas encore.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier reference -Only PremierVirage` ;
  - `-Palier unit,architecture` ;
  - puis `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-race-report docs/mesures/ia-perception-reference.md`, en arrière-plan.
- **Critère de sortie.** Rapport, scénarios, outil et seuils du § 3 commités. Les Acquis proposés donnent `T_seul`, `W`, `R5`, `Rv`, `Rl`, les seuils fixés, la durée réelle d'une course de 5 tours, l'empreinte du point 5 et les µs par lot du point 6.
