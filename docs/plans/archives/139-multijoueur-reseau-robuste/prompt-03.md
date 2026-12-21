# Prompt 03 — Mode en pipeline du monde des IA

Modèle : Sonnet, thinking high (égalité au bit près, threads sans verrou)

Contrats à lire : [contrat-pipeline.md](contrat-pipeline.md), [contrat-piste.md](contrat-piste.md) (section 3).

- **Objectif** : option `session.aiPipeline` ; files sans verrou à un producteur et un consommateur dans les transports ; `PipelinedLocalServer` et son thread ; registre des contacts séparé par côté ; scénario d'égalité au bit près ; cas de banc.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/InMemoryRaceLink.cs`, `SimulatedNetwork.cs` (files et arène) ;
  - `src/RacingGame.Race.Server/LocalRaceComposer.cs`, `RaceServer.cs`, `src/RacingGame.Session/Race/ContactLedger.cs`, `CarWorld.Workers.cs` (réveil des workers) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`ConfigureRace`, `AdvanceCore`), `PhysicsSession.Opponents.cs`, `PhysicsSession.Contacts.cs` (lectures de `ILocalCarServer`) ;
  - chaîne de l'option : `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (`session.netLatencyMs`), `SessionRequest`, `HostOptionsMapping`, `HostOptions`, `GameHost.Compose.cs`, `src/RacingGame.Session/Hosting/RaceComposition.cs` ; `src/RacingGame.Launcher/OptionHelp.cs` ;
  - `tests/RacingGame.Bench/Ports/RealtimeAdversaireTests.cs`, `tests/RacingGame.Reference.Tests/Multijoueur/ContactConnexionTests.cs` (grille resserrée).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/PipelineTests.cs` (1 000 et 2 000 Hz) ; cas de banc du contrat.
- **Règles** :
  - sans l'option, rien de nouveau composé : solo inchangé au bit près ;
  - aucun `lock`, `Monitor`, `Mutex` ni `SemaphoreSlim` dans le pas ; aucune allocation dans le pas ;
  - banc : session `Console`, machine au repos ; tout `AVERT` signalé ;
  - ne pas modifier le scénario ni son critère ; un écart = `Bloqué (échec : …)` avec le premier pas et la première voiture différents.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Pipeline` (trois fois) ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme` ;
  - `-Palier bench -Only RealtimeAdversaire` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent trois fois de suite ; le compte rendu donne les µs par lot des deux modes à 1 000 et 2 000 Hz.