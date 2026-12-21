# Prompt 02 — Transport UDP avec LiteNetLib

Modèle : Sonnet, thinking high (threads sans verrou, signature)

Contrats à lire : [contrat-udp.md](contrat-udp.md) (sections 1 à 5), [contrat-fil.md](contrat-fil.md) (sections 1 et 2).

- **Objectif** : projet `RacingGame.Race.Udp` (catégorie `transport`, paquet LiteNetLib) ; `UdpRaceHost`, `UdpRaceClient`, `UdpPump`, anneaux d'octets SPSC ; canaux fiable et non fiable ; routage ; signature HMAC (`UseKeys`) ; conditions injectées en pas (`UseRate`) ; `RaceServer` et `RemoteRaceClient` appellent `UseKeys` à l'acceptation quand le transport le propose (interface `ISignedConnection` dans `Race.Protocol`, implémentée par les deux extrémités UDP).
- **Fichiers de départ** :
  - `src/ProjectGraph.props`, `tests/RacingGame.Architecture.Tests/Projets/ArchitectureScenarios.cs` (ensemble exact des catégories), `docs/ARCHITECTURE.md` (liste des catégories), `src/determinisme-adaptateurs.txt` ;
  - `src/RacingGame.Race.Protocol/SimulatedNetwork.cs` (`Post`, routage, `Connect`, répartition fiable / non fiable, décimation `StateRateHz`), `DeterministicRandom`, `NetworkConditions.cs` ;
  - `src/RacingGame.Race.Protocol/JoinMessages.cs` (`RemoteRaceClient`, `JoinPayloads.FirstAddress`) ; `src/RacingGame.Race.Server/RaceServer.Join.cs` (acceptation, jeton, `SessionKey`).
- **Tests** : `tests/RacingGame.Race.Tests/UdpSignatureTests.cs` (cas numériques du § 4) ; `tests/RacingGame.Race.Tests/UdpTransportTests.cs` sur 127.0.0.1, port éphémère : connexion, adresse 128 attribuée, aller-retour de chaque type de message, diffusion à deux clients, 9e client refusé, état plus ancien ignoré, trame falsifiée ignorée (`BadSignature`), déconnexion qui libère l'adresse, 0 octet alloué sur le thread appelant `Post`/`Drain` après 1 s.
- **Règles** :
  - jamais d'écoute hors 127.0.0.1 dans un test (pare-feu) ;
  - aucun appel LiteNetLib dans `Post` ni `Drain` ; aucun verrou dans le pas ;
  - restauration NuGet : si le paquet ne se télécharge pas (pas de réseau), `Bloqué (information manquante : accès à NuGet)` ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Udp` ;
  - `-Palier unit -Only Join` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne la version de LiteNetLib retenue.
