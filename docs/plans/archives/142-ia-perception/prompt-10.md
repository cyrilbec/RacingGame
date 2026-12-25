# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- **Contrôles**, à lancer une fois chacun (les longs, en arrière-plan) :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference` (environ 16 min) ;
  - `-Palier e2e` ;
  - `-Palier bench -Only RealtimeAdversaire` puis `-Only RealtimeBench` : aucun `AVERT` à 1 000 et 2 000 Hz avec 31 IA ; un `AVERT` se confirme au repos avant d'être signalé.
  - Pas de `verify.ps1`, de `verify-quick.ps1` ni de `-Palier tout`.
- **Documentation.**
  - `src/RacingGame.AI/README.md` : `TacticalPlanner`, `TacticalSettings`, `AiDriver.Tactics`, décalage et plafond de vitesse.
  - `src/RacingGame.Session/README.md` : `RaceView`, `IDriverCommandSource.BindRaceView` et `UsesRaceView`, `CarWorld.UseRaceView`.
  - `src/RacingGame.Race.Server/README.md` : `RaceViewBuilder`, `AiRoster` (`avoidance`), construction de la vue dans `RaceServer.AdvanceStep`, extrapolation des humains.
  - `src/RacingGame.DevTools/README.md` : `--ai-race-report` ; `src/RacingGame.Harness/README.md` : `IaCourseScenarios`.
  - `docs/ARCHITECTURE.md` : une ligne dans la section du serveur de course.
  - `docs/plans/etudes/cadrage-ia-course.md` : ligne « Plan 2 » vers l'archive, avec les chiffres clés des Acquis.
  - `python -I tools/check_docs.py` sans erreur.
- **Archivage.**
  - `git mv docs/plans/142-ia-perception docs/plans/archives/`.
  - Liens relatifs corrigés (`../etudes/` devient `../../etudes/`).
  - `python -I tools/check_plans.py` sans erreur, puis commit.
- **Critère de sortie.** Contrôles passés (échecs préexistants signalés comme tels, notamment `RollbackTests.NoAllocationInTheStep`, qui dépend de l'environnement), docs à jour, plan archivé.
