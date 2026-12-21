# Prompt 05 — Options, code de connexion et launcher

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-programmes.md](contrat-programmes.md) (section 2).

- **Objectif** : `OptionKind.Text` et son champ de texte dans le launcher ; options `session.multiplayer`, `session.joinCode`, `session.hostPort`, `session.connectionCode`, `session.newHostKey` et leurs visibilités ; clé enregistrée dans les réglages ; `ConnectionCode` (Race.Protocol), `LocalAddress` (Race.Udp), `HostKeys` (Host) ; `BuildRequest` remplit les champs du prompt 04 ; aides du launcher.
- **Fichiers de départ** :
  - `src/RacingGame.Host.Contract.Launcher/OptionTypes.cs` (`OptionKind`, `OptionValue`) ;
  - `src/RacingGame.Launcher/OptionReader.cs` et la vue qui rend une option par son `OptionKind` (à retrouver par grep de `OptionKind.Choice` dans `src/RacingGame.Launcher`) ; `OptionHelp.cs` ;
  - `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (`session.opponents`, `session.aiPipeline`, `BuildRequest`), la classe des réglages enregistrés (`_settings`) ;
  - `src/determinisme-adaptateurs.txt`.
- **Tests** : `tests/RacingGame.Race.Tests/ConnectionCodeTests.cs` (cas du § 2) ; dans les tests existants du catalogue (`tests/RacingGame.Host.Tests`, à retrouver par grep de `session.aiPipeline`) : visibilités par mode et clé relue identique après rechargement des réglages.
- **Règles** :
  - aucune option existante ne change de valeur par défaut ; mode `aucun` = comportement actuel ;
  - ne pas modifier les cas du contrat ; un cas faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only ConnectionCode` ;
  - `-Palier unit -Only Option` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; `dotnet build src/RacingGame.Launcher -c Release` sans avertissement.
