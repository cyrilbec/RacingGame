# Prompt 01 — Scénario D1 et diagnostic

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenario.md](contrat-scenario.md).

- **Objectif.** Écrire D1 et ses compteurs, le lancer, et établir pourquoi les IA ne passent pas. Aucun changement de comportement.
- **Fichiers de départ.** `src/RacingGame.Harness/IaCourseScenarios.cs` (`CourseSpec`, `Run`, `PlayerSlot`), `src/RacingGame.Harness/IaCourseScenarios.Scenarios.cs` (`CourseSeizeIa`, `ScenarioIds`), `tests/RacingGame.Reference.Tests/Ia/IaCourseTests.cs`, `src/RacingGame.AI/RacecraftPlanner.cs` (`Select`, `SetMode`), `src/RacingGame.AI/RacecraftPlanner.Modes.cs` (`StartsAttack`, `AttackHolds`, `SideIsFree`).
- **Sortie.** `docs/mesures/ia-depassement.md` : les chiffres de D1 et, en trois phrases au plus, la cause dominante avec les nombres qui la montrent. Les Acquis proposés la reprennent.
- **Scénarios d'itération.** `./tools/test.ps1 -Palier reference -Only VoitureLente` ; `-Palier unit,architecture` ; `-Palier reference -Only MemeGraineCourse` (les compteurs ne changent aucune pose).
- **Critère de sortie.** D1 échoue pour la raison décrite, commité ainsi ; cause établie et chiffrée. Le prompt est `Fait` avec D1 en échec.
