# Prompt 02 — Format, phases, feux et retenue des IA

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-directeur.md](contrat-directeur.md) (sections « Format et composition », « Phases et feux », « Retenue des IA », « Événements »).

- **Objectif** : l'option « Tours de course » va du launcher au directeur ; en course, le directeur suit les phases `Grid`, `Lights` puis `Racing`, émet les feux et l'extinction, et retient les IA jusqu'au départ. En partie libre, rien ne change au bit près.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceDirector.cs` (`Join`, `OnStep`, `Reset`), `RaceServer.AdvanceStep`, `LocalRaceComposer.Attach` ;
  - `src/RacingGame.Race.Protocol/Messages.cs` (`RaceEventKind`) ;
  - `src/RacingGame.Session/IDriverCommandSource.cs`, `src/RacingGame.Physics/Contracts/DriverInputs.cs` ;
  - `src/RacingGame.Session/Hosting/RaceComposition.cs` (`RaceCompositionContext`), `SessionComposer.cs` (`SessionCompositionRequest`) ;
  - `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (`session.opponents`), `SessionRequest`, `HostOptionsMapping`, `HostOptions`, `GameHost.Compose.cs` ; `src/RacingGame.Launcher/OptionHelp.cs` (aide de l'option).
- **Tests** : `tests/RacingGame.Race.Tests/RaceDirectorPhaseTests.cs` (cas du contrat à 1 000 et 400 Hz, retenue avant S, pilote après, partie libre sans retenue).
- **Règles** :
  - Partie libre : aucun objet nouveau composé ; les courses de référence ne se régénèrent pas.
  - Aucune allocation dans le pas.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only RaceDirector` ;
  - `-Palier reference -Only CourseConforme` et `-Only Determinisme` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; l'option apparaît dans le launcher (catalogue) avec son aide.
