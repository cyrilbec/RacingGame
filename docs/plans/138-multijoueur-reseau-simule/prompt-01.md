# Prompt 01 — Transport simulé : latence, gigue, pertes

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-transport.md](contrat-transport.md) (sections 1 et 2).

- **Objectif** : `NetworkConditions`, `DeterministicRandom`, `IParticipantClock`, `ManualClock` et `SimulatedNetwork` dans `RacingGame.Race.Protocol`, conformes au contrat : délais, canaux fiable et non fiable, limite des états, plusieurs clients, `Broadcast`, `Bypass`, compteurs. Rien n'est encore branché dans le jeu.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/Messages.cs` (`IRaceConnection`, `MessageHeader`, `ParticipantId`, `RaceLinkOptions`) ;
  - `src/RacingGame.Race.Protocol/InMemoryRaceLink.cs` (modèle : anneaux typés, `Endpoint`, `Dropped`) ;
  - `src/RacingGame.Physics/Contracts` (`SimulationRate`) ;
  - `tests/RacingGame.Race.Tests/InMemoryRaceLinkTests.cs` (style des tests).
- **Tests** : `tests/RacingGame.Race.Tests/SimulatedNetworkTests.cs` et `DeterministicRandomTests.cs`, avec tous les cas de référence du contrat (§ 1 et § 2).
- **Règles** :
  - aucune allocation après la construction ; aucun `Random`, aucune horloge murale (RG2009) ;
  - `InMemoryRaceLink` inchangé ;
  - ne pas modifier les cas de référence du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only SimulatedNetwork` et `-Only DeterministicRandom` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.