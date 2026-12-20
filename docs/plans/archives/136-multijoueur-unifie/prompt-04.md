# Prompt 04 — Serveur local, voitures distantes et composition

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-monde.md](contrat-monde.md), [contrat-protocole.md](contrat-protocole.md), [contrat-mesures.md](contrat-mesures.md).

- **Objectif** : les adversaires sortent de `PhysicsSession` et passent par `RaceServer`, `AiWorld` et `InMemoryRaceLink`, en mode synchrone. La session les voit par `RemoteCarSet`. L'hôte compose toujours un serveur local, même sans adversaire, ce qui couvre le contre-la-montre. Le contrat client (`FrameView`) ne change pas.
- **Fichiers de départ** :
  - `src/RacingGame.Session/Hosting/SessionComposer.cs` (`SessionComposer.Compose`, `SessionCompositionRequest`, `OpponentRequest`, `ComposedSession`) ;
  - `src/RacingGame.Session/PhysicsSession.cs` (`AdvanceCore`, `AddOpponent`) ;
  - `src/RacingGame.Session/Race/CarWorld*.cs` et `src/RacingGame.Session/Race/RemoteCarBody.cs` ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (`GameHost.Compose`, `OpponentRequests`, `AiOpponentFactory`) ;
  - `src/RacingGame.Host/OpponentPublisher.cs` (lecture seule : `PublishedStep.Opponents` doit rester équivalent) ;
  - `src/RacingGame.Race.Server/RaceServer.cs`.
- **Appelants à migrer** : grep `AddOpponent(` et `Opponents:` dans `src/` et `tests/`. Les scénarios de `Harness` passent par `LocalRaceComposer.Attach`.
- **Contacts entre le joueur et une IA** : il n'y en a aucun jusqu'au prompt 05.
  - Les tests qui l'exigent passent en `Skip("contacts par la connexion : prompt 05")`.
  - Les contacts entre IA restent dans `CarWorld`, symétriques entre IA seulement (`CarContactSolver.Resolve` sur les corps du monde).
- **Règles** :
  - Ne pas modifier les tests de `Multijoueur` ni leurs constantes : la parité des temps au tour à ±0,5 % doit tenir.
  - Aucune allocation dans le pas, aucun thread nouveau et aucune horloge.
  - Sans adversaire, la sortie est identique au bit près. Un écart est un `Bloqué (échec : …)`.
  - Mettre à jour `src/RacingGame.Race.Server/README.md` et la section « Adversaires » des points d'extension de `docs/ARCHITECTURE.md`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Only SoloIdentical` ;
  - `-Only Parallelisme` ;
  - `-Palier unit -Only Race` ;
  - `-Palier unit -Only Allocations` ;
  - `-Palier unit -Only Frontiere`.
- **Critère de sortie** :
  - la parité du peloton est tenue ;
  - la sortie solo est identique au bit près ;
  - aucune allocation ;
  - `Dropped` = 0 ;
  - le palier `unit,architecture` passe ;
  - la liste des tests passés en `Skip` figure dans le compte rendu.
