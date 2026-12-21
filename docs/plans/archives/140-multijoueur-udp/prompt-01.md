# Prompt 01 — Encodage binaire, version et empreintes à la poignée de main

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-fil.md](contrat-fil.md).

- **Objectif** : `WireCodec` (trame, en-tête, corps de chaque message, charges utiles), `WireResult`, `ProtocolVersion` ; `JoinRequest` étendu (version, signature du solveur, empreintes du circuit, des conditions et du véhicule), nouvelles raisons de refus, `RaceServer.RequireFingerprints` et `UseContent` ; texte des refus côté client.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/Messages.cs` (tous les messages), `Payload.cs` (`PayloadMessage`, `PayloadWriter`, `PayloadReader`), `JoinMessages.cs` (`JoinPayloads`, `JoinRefusal`, `RemoteRaceClient`) ;
  - `src/RacingGame.Race.Server/RaceServer.Join.cs` (traitement de `JoinRequest`) ;
  - `src/RacingGame.Session/Replay/ReplayHash.cs` (`OfFile`), `ReplayHeader.CurrentSolverVersion`, `RacingGame.Physics.Contracts.PhysicsModelSignature` ;
  - `src/RacingGame.Harness/NetworkRig.cs` (garde la requête de 32 octets : `RequireFingerprints` faux).
- **Tests** : `tests/RacingGame.Race.Tests/WireCodecTests.cs` (cas du § 4) ; cas de refus ajoutés à `tests/RacingGame.Race.Tests/JoinTests.cs`.
- **Règles** :
  - aucune allocation à l'encodage ni au décodage ; aucune quantification ;
  - solo, `InMemoryRaceLink` et `NetworkRig` inchangés (les scénarios `Multijoueur` repassent sans changement de seuil) ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only WireCodec` puis `-Only Join` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne la taille en octets d'un état, d'un contact, d'un événement, d'une horloge et de la description de la `porsche_992_gt3_cup`.
