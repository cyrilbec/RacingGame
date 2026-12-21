# Prompt 02 — Serveur autonome et banc à deux clients

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-transport.md](contrat-transport.md) (sections 3 et 4).

- **Objectif** : un `RaceServer` qui avance seul et gère plusieurs humains (identifiants, présentation, relais des descriptions et des états) ; des sessions clientes en mode distant ; le banc `NetworkRig` sur horloge vraie ; le scénario `DeuxClientsScenarios.SansDefaut`. Le solo reste identique au bit près.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceServer.cs` (`AdvanceStep`, `OnCarState`, `OnCarDescription`, `ObserveCars`, `Reset`), `RaceDirector.cs` (`Join`, `Observe`), `AiWorld.cs`, `LocalRaceComposer.cs` ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`ConfigureRace`, `AdvanceCore`), `PhysicsSession.Contacts.cs` (`PostPlayerState`), `PhysicsSession.Opponents.cs` (remise à zéro sans serveur local) ;
  - `src/RacingGame.Session/Race/RemoteCarSet.cs` (créneaux, `OnCarState`, `Fill`) ;
  - `src/RacingGame.Harness/AiDriverScenarios.cs` (ovale synthétique), `src/RacingGame.Host/GameHost.cs` (`AiOpponentFactory`) ;
  - `src/RacingGame.Race.Protocol/SimulatedNetwork.cs` (prompt 01).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/DeuxClientsTests.cs` (scénario du contrat) ; `tests/RacingGame.Race.Tests/RaceServerTests.cs` : attribution des identifiants (IA 1 à N, humains 0 puis N + 1…), relais d'une description et d'un état en `Broadcast`.
- **Règles** :
  - en solo, aucun comportement changé : `CourseConforme`, `Determinisme` et `HoteReference` passent sans régénération ;
  - aucune allocation dans le pas, serveur et clients ;
  - `PhysicsSession.cs` ne dépasse pas 500 lignes (fichiers partiels) ;
  - ne pas modifier les critères du scénario ; un critère faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only DeuxClients` ;
  - `-Palier unit -Only RaceServer` ;
  - `-Palier reference -Only CourseConforme`, `-Only Determinisme` ; `-Palier e2e -Only HoteReference` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.