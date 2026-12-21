# Prompt 01 — Messages à charge utile et classement sérialisé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-piste.md](contrat-piste.md) (sections 1 et 2).

- **Objectif** : `PayloadMessage`, `PayloadWriter`, `PayloadReader`, l'arène d'octets des transports, `OnPayload` ; en mode réseau, le classement part sérialisé et le client le relit dans sa propre copie.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/Messages.cs` (`IRaceConnection`, `IRaceMessageSink`), `InMemoryRaceLink.cs`, `SimulatedNetwork.cs`, `ClockedConnection.cs`, `Standings.cs` (`StandingsTable`, `StandingsEntry`, `StandingsMessage`) ;
  - `src/RacingGame.Race.Server/RaceDirector.cs` (émission du classement), `RaceServer.cs` ;
  - `src/RacingGame.Session/Race/RaceStatusTracker.cs` (`OnStandings`, `PoolSource`), `src/RacingGame.Session/Replay/ReplayRaceConnection.cs` ;
  - `src/RacingGame.Harness/CourseTroisToursScenarios.cs` et `NetworkRig.cs` (connexions de test qui implémentent `IRaceConnection`).
- **Tests** : `tests/RacingGame.Race.Tests/PayloadTests.cs` (écriture puis lecture de chaque type, arène pleine → `Dropped`, longueur maximale, copie à l'envoi : modifier la source après `Post` ne change pas la livraison, 0 octet alloué) ; classement : table de 32 entrées aller-retour, `SerializedBytes` ; `DeuxClientsTests` : en course, chaque client du banc reçoit le classement.
- **Règles** :
  - solo inchangé au bit près : `CourseConforme`, `Determinisme`, `HoteReference` sans régénération ; `CourseTroisToursTests` passe ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Payload` et `-Only RaceStandings` ;
  - `-Palier reference -Only DeuxClients`, `-Only CourseTroisTours`, `-Only CourseConforme`, `-Only Determinisme` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.