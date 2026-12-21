# Prompt 06 — Serveur dédié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-programmes.md](contrat-programmes.md) (section 3).

- **Objectif** : projet `RacingGame.Race.Dedicated` ; lecture et validation de `server.json` ; chargement du contenu ; composition par `ComposeNetworkServer` ; `DedicatedLoop` ; ligne d'état ; code de connexion ; arrêt propre ; compilation `linux-x64`.
- **Fichiers de départ** :
  - `src/RacingGame.Harness/HarnessLoader.cs` (`LoadStage`, `LoadConfiguration` : appels à reprendre), `src/RacingGame.Session/StagePackage.cs`, `src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs` ;
  - `src/RacingGame.Harness/NetworkRig.cs` (construction du `RaceCompositionContext` du serveur, conditions de pluie) ; le code de l'hôte qui transforme un préréglage météo en conditions (à retrouver par grep de `WeatherPresets.Create` dans `src/RacingGame.Host`) ;
  - `src/RacingGame.Race.Server/LocalRaceComposer.cs` (`ComposeNetworkServer`, prompt 04) ; `src/RacingGame.Race.Protocol/ConnectionCode.cs`, `src/RacingGame.Race.Udp/LocalAddress.cs` (prompt 05) ;
  - `src/RacingGame.DevTools/Program.cs` (modèle de programme console : encodage, `HeadlessEnvironment.Apply`) ;
  - `src/ProjectGraph.props`, `tests/RacingGame.Architecture.Tests/Projets/ArchitectureScenarios.cs`.
- **Tests** : `tests/RacingGame.Race.Tests/DedicatedServerTests.cs` (scénario du § 3 ; validation de `server.json` : champ inconnu, port hors bornes, circuit absent → code 2).
- **Règles** :
  - écoute sur 127.0.0.1 dans les tests (`"bind"`) ;
  - aucune référence à l'hôte ni aux clients ; règle d'architecture ajoutée et vérifiée ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only DedicatedServer` (ou le palier où le test est rangé) ;
  - `dotnet build src/RacingGame.Race.Dedicated -c Release -r linux-x64` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; la compilation `linux-x64` passe sans avertissement ; le compte rendu donne le retard abandonné relevé pendant le scénario.
