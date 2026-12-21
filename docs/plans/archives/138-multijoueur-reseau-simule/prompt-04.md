# Prompt 04 — Prédiction des voitures distantes et réseau simulé en jeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-prediction.md](contrat-prediction.md), [contrat-transport.md](contrat-transport.md) (section 2).

- **Objectif** : commandes publiées par les IA ; `RemoteCarPredictor` (M0, M1, M2), choix du modèle par le scénario, correction lissée branchée dans `RemoteCarSet` et `RemoteCarBody` quand les conditions réseau existent ; options `session.netLatencyMs` et `session.netLossPercent` jusqu'à `LocalRaceComposer` (`SimulatedNetwork`, `SimulatedLocalServer`).
- **Fichiers de départ** :
  - `src/RacingGame.Session/Race/RemoteCarBody.cs` (`SetSample`, `PredictTo`), `RemoteCarSet.cs` (`OnCarState`, `Fill`) ;
  - `src/RacingGame.Race.Server/AiWorld.cs` (`PostStates`), `LocalRaceComposer.cs` (`Attach`) ; `src/RacingGame.Session/PhysicsSession.Contacts.cs` (`PostPlayerState`) ;
  - `src/RacingGame.Session/Hosting/RaceComposition.cs` (`RaceCompositionContext`), `SessionComposer.cs` ;
  - `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (`session.raceLaps`), `SessionRequest`, `HostOptionsMapping`, `HostOptions`, `GameHost.Compose.cs` ; `src/RacingGame.Launcher/OptionHelp.cs`.
- **Tests** : `tests/RacingGame.Session.Tests/RemoteCarPredictorTests.cs` (cas du contrat) ; `tests/RacingGame.Reference.Tests/Multijoueur/PredictionTests.cs` (scénario de Sebring, M0/M1/M2) ; test de la chaîne des options dans `tests/RacingGame.Host.Tests`.
- **Règles** :
  - sans conditions réseau, bits inchangés : `CourseConforme`, `Determinisme`, `HoteReference` sans régénération ;
  - aucune allocation dans le pas ;
  - ne pas modifier les cas ni le seuil de 0,5 m ; aucun modèle sous 0,5 m = `Bloqué (échec : …)` avec les chiffres.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only RemoteCarPredictor` ;
  - `-Palier reference -Only Prediction` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme` ; `-Palier e2e -Only HoteReference` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne max et 99ᵉ centile des trois modèles et le modèle retenu ; les options apparaissent dans le launcher avec leur aide.