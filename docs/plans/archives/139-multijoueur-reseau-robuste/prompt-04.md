# Prompt 04 — Poignée de main, clé de partie et jeton

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-participants.md](contrat-participants.md) (sections 1 et 2, cas unitaires du § 6).

- **Objectif** : adresses de connexion et `From` écrit par le transport ; `ISessionSecrets` (production et semé) ; `JoinRequest`, `JoinAccepted`, `JoinRefused` ; table des connexions du serveur, refus et usurpation ignorée ; `RemoteRaceClient` ; `NetworkRig` passe par la poignée de main. Le paragraphe HMAC reste une conception : aucun code.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Protocol/SimulatedNetwork.cs` (`Connect`, `Post`), `Payload.cs` (prompt 01), `Messages.cs` ;
  - `src/RacingGame.Race.Server/RaceServer.cs` (`IsHuman`, `HumanId`, `OnCarDescription`, `OnCarState`, `OnContact`, `OnRaceEvent`) ;
  - `src/RacingGame.Harness/NetworkRig.cs` ; `src/determinisme-adaptateurs.txt`.
- **Tests** : `tests/RacingGame.Race.Tests/JoinTests.cs` (cas du contrat) ; `DeuxClientsTests`, `HorlogeTests`, `ContactReseauTests` et `PisteReseauTests` repassent avec la poignée de main.
- **Règles** :
  - solo et `InMemoryRaceLink` inchangés ;
  - `RandomNumberGenerator` seulement dans `RandomSessionSecrets` (RG2009) ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Join` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.