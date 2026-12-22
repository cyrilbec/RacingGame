# Prompt 04 — Scénarios du rythme et squelette du style

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scenarios.md](contrat-scenarios.md), [contrat-pilotes.md](contrat-pilotes.md) (§ 1 à 4).

- **Objectif.** Écrire les tests avant le code.
  - Écrire `AiRandom`, `DriverPersonality` et `AiLevel` **complets** (§ 1 à 3, avec S = 1,0 provisoire), puis U1, U2 et U3, qui doivent passer.
  - Écrire `DriverStyle` (§ 4) complet. `AiDriver.Style` existe, mais `AiDriver` ne l'utilise pas encore : il n'a pas encore de zones ni de facteur.
  - Écrire U4, et S1 à S6 dans `IaRythmeScenarios` et `IaRythmeTests`. S3 et S6 peuvent échouer tant que le prompt 05 n'a pas branché le style : le noter au compte rendu, cas par cas.
- **Fichiers de départ.**
  - `src/RacingGame.AI/AiDriver.cs` (constructeur, `Reset`, `GetCommand`, `RefreshWetProfile`, `LoopsCompleted`) et `src/RacingGame.AI/LapSimulation.cs` (`RunStint`, prompt 01).
  - `src/RacingGame.AI/LearnedLine.cs` (prompt 02).
  - `src/RacingGame.Harness/AiDriverScenarios.cs` (chargement de Sebring et des caractéristiques).
  - `tests/RacingGame.Reference.Tests/Collections.cs` (collections existantes).
- **Règles.**
  - Les seuils de `contrat-scenarios.md` sont recopiés tels quels.
  - `AiDriver` sans style reste identique au bit près : `-Only AiOptimalReplay` et `-Only AiDriver` passent sans changement.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only Style` ;
  - `-Palier reference -Only IaRythme` (échecs attendus listés) ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - U1 à U4 passent.
  - S1 à S6 compilent et s'exécutent.
  - Le compte rendu donne leur état, cas par cas, avec les chiffres mesurés.
