# Prompt 03 — Vue de course : `RaceView`, `RaceViewBuilder`, liaison aux pilotes

Modèle : Sonnet, thinking high (0 allocation dans le pas, égalité au bit sans vue)

Contrats à lire : [contrat-vue.md](contrat-vue.md) (§ 1 à 5).

- **Objectif.**
  - Implémenter `RaceView` et `RaceViewBuilder` (hors `Build`, avec `Due`, `Begin`, `AddAi`, `AddHuman`, `End`, `Predict`, `SigmaOf`, `SetExtent`).
  - Ajouter `UsesRaceView` et `BindRaceView` à `IDriverCommandSource`, les transmettre dans `StartGateDriver` et `OpponentCadenceSource`, et dans toute autre enveloppe trouvée par `void BindTrackState`.
  - Ajouter `CarWorld.UseRaceView` et `CarWorld.WantsRaceView`, puis `RaceViewBuilder.Build(step, CarWorld, …)`.
  - Faire passer les tests U1 et U2.
- **Fichiers de départ.**
  - `src/RacingGame.Session/Race/RaceView.cs` et `src/RacingGame.Race.Server/RaceViewBuilder.cs` (squelettes du prompt 02).
  - `src/RacingGame.Session/IDriverCommandSource.cs` (modèle : `BindTrackState`), `src/RacingGame.Session/Race/CarWorld.cs` (`Add`, `ConfigureTrack`, tableau `_opponentSources`).
  - `src/RacingGame.Race.Server/StartGateDriver.cs`, `src/RacingGame.AI/OpponentCadence.cs` (`OpponentCadenceSource`).
  - `RoadAlignment.Project`, `RoadAlignment.At`, `RoadFrame.Forward`.
- **Règles.**
  - Rien n'appelle encore `UseRaceView` ni `Build` : sans eux, tout reste identique au bit près.
  - `Set`, `Seal`, `Car`, `RankOf`, `IdAtRank`, `GapAhead`, `Begin`, `AddAi`, `AddHuman` et `End` n'allouent rien ; `Seal` est un tri par insertion sur tableaux fixes.
  - Les tests U1 et U2 et leurs valeurs sont intouchables : un écart est `Bloqué (échec : …)`, sauf le signe du test de signe, qui se règle par la négation du § 1.
- **Scénarios d'itération.** `./tools/test.ps1 -Palier unit -Only RaceView`, puis `-Palier unit,architecture`, puis `-Palier reference -Only Determinisme`.
- **Critère de sortie.** U1 et U2 passent ; architecture sans échec ; `Determinisme` inchangé. Le compte rendu liste les enveloppes de `IDriverCommandSource` trouvées et celles modifiées.
