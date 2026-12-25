# Prompt 02 — Squelettes et tests de la vue et du planificateur

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-vue.md](contrat-vue.md) (§ 2, 4 et 5), [contrat-planificateur.md](contrat-planificateur.md) (§ 1 et 5), [contrat-scenarios.md](contrat-scenarios.md) (U1 à U3).

- **Objectif.**
  - Créer les types des contrats avec leurs signatures exactes et des corps `throw new NotImplementedException()` : `RaceViewCar`, `RaceView`, `RaceViewBuilder` (hors `Build(…, CarWorld, …)`, qui vient au prompt 03), `TacticalSettings`, `TacticalSelf`, `TacticalPlan`, `TacticalPlanner`.
  - Écrire les tests unitaires U1, U2 et U3 avec les valeurs des contrats, sans les modifier. Ils échouent tant que le code manque : c'est attendu.
- **Fichiers de départ.**
  - À créer : `src/RacingGame.Session/Race/RaceView.cs`, `src/RacingGame.Race.Server/RaceViewBuilder.cs`, `src/RacingGame.AI/TacticalPlanner.cs`.
  - Tests à créer : `tests/RacingGame.Session.Tests/Race/RaceViewTests.cs`, `tests/RacingGame.Race.Tests/RaceViewBuilderTests.cs`, `tests/RacingGame.AI.Tests/Ia/TacticalPlannerTests.cs`.
  - Modèles : `tests/RacingGame.Race.Tests/AiRosterTests.cs` (en-têtes, `Fact(DisplayName = …)`), `src/RacingGame.Physics/Contracts/CarDescription.cs` (`CarCollisionSphere`, constructeur), `src/RacingGame.Race.Protocol/Messages.cs` (`CarStateMessage`, `MessageHeader`), `RoadFrame.AtOffset`, `SyntheticStage.Build` et `SyntheticStage.Oval`.
- **Règles.**
  - Les membres publics respectent `RG1003` ; les types de `RacingGame.AI` ne dépendent que de `Session`.
  - Les cas du planificateur construisent leur `RaceView` par `Set` et `Seal` ; chaque cas A à O est un test, avec son `DisplayName`.
  - Un test n'utilise ni horloge, ni état statique, ni mesure d'allocation (celle-ci va au banc, prompt 08).
- **Scénarios d'itération.** `./tools/test.ps1 -Palier unit -Only RaceView` puis `-Only TacticalPlanner` : les tests compilent et échouent par `NotImplementedException` ; fin de prompt : `-Palier architecture`.
- **Critère de sortie.** Solution compilée, tests écrits et en échec pour la seule raison `NotImplementedException`. Le compte rendu donne le nombre de tests par fichier.
