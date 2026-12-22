# Prompt 08 — Bancs : 31 IA avec perception

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md) (B1 à B3).

- **Objectif.**
  - Ajouter à `AdversairesScenarios.CircuitLoad` la disposition « vue » : 31 IA de `AiRoster` avec perception, comme « course », et les lignes correspondantes de `RealtimeAdversaireTests` (1 000 et 2 000 Hz).
  - Écrire `RaceViewBench` (B2) : 0 octet.
  - Lancer B1 à B3, en arrière-plan et machine au repos, un fichier à la fois.
  - Remède à un `AVERT` ou à un octet alloué, dans cet ordre : allonger `stepsPerBuild` (jusqu'à 20 ms), puis `PlanPeriodSeconds` (jusqu'à 0,1), puis réduire `Neighbours`. Un `AVERT` se confirme au repos avant d'être corrigé.
- **Fichiers de départ.**
  - `src/RacingGame.Harness/AdversairesScenarios.cs` (`CircuitLoad`) et `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs` (`Peintures`, `AdversairesScenarios_CircuitLoad`).
  - Un type de banc pour B2 : modèle `PipelineBench`, à déclarer dans `src/determinisme-adaptateurs.txt` (`docs/regles-agents.md`, section « Scénarios et seuils », mesure de temps).
  - `src/RacingGame.Race.Server/LocalRaceComposer.cs` (`ComposeAi`, `stepsPerBuild`), `src/RacingGame.AI/AiDriver.cs` (`PlanPeriodSeconds`), `RaceViewBuilder.cs`.
- **Règles.**
  - Une valeur propre à la machine s'affiche sur une ligne `~`.
  - Ne jamais élargir une tolérance de cadence : corriger l'écart à la source.
  - Les seuils de C1 à C4 restent vrais après un allongement de période : relancer `PremierVirage` et `MemeGraineCourse`.
- **Scénarios d'itération.** `./tools/test.ps1 -Palier bench -Only RealtimeAdversaire`, puis `-Only RealtimeBench` ; `-Palier reference -Only PremierVirage` ; `-Palier unit,architecture`.
- **Critère de sortie.** B1, B2 et B3 sans `AVERT` ni octet alloué. Les Acquis proposés donnent les µs par lot de « vue » contre « course » (prompt 01) à 1 000 et 2 000 Hz, et les périodes retenues.
