# Prompt 05 — Les IA perçoivent : `AiDriver.Tactics`, `AiRoster`, vue du serveur

Modèle : Sonnet, thinking high (égalité au bit sans `Tactics`, 0 allocation dans le pas)

Contrats à lire : [contrat-planificateur.md](contrat-planificateur.md) (§ 4), [contrat-vue.md](contrat-vue.md) (§ 6), [contrat-scenarios.md](contrat-scenarios.md) (C5).

- **Objectif.**
  - `AiDriver.Tactics`, `UsesRaceView`, `BindRaceView`, `LateralShiftMeters`, `SpeedCapMps` et les quatre points du § 4 de `GetCommand`.
  - **`AiRoster` pose `Tactics`** : paramètre `bool avoidance = true`, et pour chaque IA `Tactics = new TacticalPlanner(stage.Course.Road, line, personality.Aggression)`, avec la `RacingLine` du pilote (à ne pas oublier : au plan 141, `BindsWetGrip` avait manqué à `AiRoster`).
  - Création de la vue dans `LocalRaceComposer.ComposeAi`, `AiWorld.Description` et `AiWorld.ViewBuilder`, construction dans `RaceServer.AdvanceStep` et `SetExtent` dans `RaceServer.OnCarDescription` (§ 6).
  - `IaCourseScenarios.Race` reçoit `avoidance` ; écrire C5 avec l'empreinte du prompt 01.
- **Fichiers de départ.**
  - `src/RacingGame.AI/AiDriver.cs` (`GetCommand`, `Reset`, `UpdateRecovery`, `BindTrackState`, `Approach`).
  - `src/RacingGame.Race.Server/AiRoster.cs` (`Factory`), `LocalRaceComposer.cs` (`ComposeAi`), `AiWorld.cs` (`Add`), `RaceServer.cs` (`AdvanceStep`, `OnCarDescription`, `_state`, `_seen`, `_hasState`, `HasLeft`, `IsHuman`).
  - `src/RacingGame.Harness/IaCourseScenarios.cs`, `tests/RacingGame.Reference.Tests/Ia/IaCourseTests.cs`.
- **Règles.**
  - Sans `Tactics`, aucun calcul ne change : `Determinisme`, `CourseConforme`, `HoteReference`, `AiOptimalReplay` et `IaRythme` passent sans régénération.
  - Aucun `ReadOnlySpan` ni tableau alloué dans le pas ; le tableau `active` de `RaceServer` est alloué une fois.
  - Ne pas modifier C1, C2, C4 ni leurs seuils.
- **Scénarios d'itération.** Un seul à la fois :
  - `./tools/test.ps1 -Palier unit,architecture` ;
  - `-Palier reference -Only SansVueIdentique` ;
  - `-Only PremierVirage` (peut encore échouer : réglage au prompt 06) ;
  - `-Only IaRythme`, `-Only Determinisme`, `-Only CourseConforme`, `-Only HoteReference`, `-Only AiOptimalReplay` (palier `reference`).
- **Critère de sortie.** C5 et les cinq scénarios de non-régression passent. Le compte rendu donne, pour `PremierVirage`, les épisodes de contact par graine et les décalages et plafonds les plus forts observés.
