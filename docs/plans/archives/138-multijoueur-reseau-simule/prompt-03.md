# Prompt 03 — Horloge : synchronisation et correction de cadence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-transport.md](contrat-transport.md) (section 5, et section 4 pour le banc).

- **Objectif** : `ClockMessage`, `ClockSync` (estimation, synchronisation initiale, régulateur), `ClockedConnection` côté client, réponse `Pong` du serveur ; branchement dans `NetworkRig` (la cadence du client suit `Rate`, l'offset vient de la synchronisation) ; scénario `HorlogeScenarios.Derive` sans physique.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/Messages.cs` (`IRaceConnection`, `IRaceMessageSink`), `InMemoryRaceLink.cs`, `SimulatedNetwork.cs` ;
  - `src/RacingGame.Session/Replay` (`ReplayRaceConnection`) ;
  - `src/RacingGame.Race.Server/RaceServer.cs` (`IRaceMessageSink`) ;
  - `src/RacingGame.Harness/NetworkRig.cs`, `DeuxClientsScenarios.cs` (prompt 02).
- **Tests** : `tests/RacingGame.Race.Tests/ClockSyncTests.cs` (cas unitaires du contrat) ; `tests/RacingGame.Reference.Tests/Multijoueur/HorlogeTests.cs` (scénario de dérive) ; `DeuxClientsTests` repasse avec la synchronisation.
- **Règles** :
  - aucune allocation dans le pas ; aucune horloge murale ;
  - après la synchronisation initiale, aucun saut de pas ;
  - ne pas modifier les cas ni les seuils du contrat ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only ClockSync` ;
  - `-Palier reference -Only Horloge` et `-Only DeuxClients` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne l'erreur de pas maximale et `|Rate|` maximal du scénario.