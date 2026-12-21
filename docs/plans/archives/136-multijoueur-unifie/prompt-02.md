# Prompt 02 — Projets et protocole

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-protocole.md](contrat-protocole.md).

- **Objectif** : créer `RacingGame.Race.Protocol` (messages, interfaces, `InMemoryRaceLink`), un `RacingGame.Race.Server` vide (le projet, son `README.md` et une classe `RaceServer` réduite à son constructeur, à compléter au prompt 04) et `tests/RacingGame.Race.Tests`. Le jeu ne change pas de comportement.
- **Fichiers de départ** :
  - `src/ProjectGraph.props` et `tests/ProjectGraph.props` ;
  - `src/RacingGame.AI/RacingGame.AI.csproj`, comme modèle ;
  - `tests/RacingGame.AI.Tests/RacingGame.AI.Tests.csproj` et `tests/unit.slnf` ;
  - `docs/ARCHITECTURE.md` (tableau « Modules » et « Dépendances ») ;
  - `tests/RacingGame.Architecture.Tests/Projets/ArchitectureScenarios.cs` (`ArchitectureScenarios.VerifyProjects`).
  - `RacingGame.slnx` ou la solution racine, si elle liste les projets : vérifier par grep de `RacingGame.AI.csproj`.
- **Conventions** :
  - `CarAppearance` reprend les types des champs d'`OpponentState` (`src/RacingGame.Session/OpponentState.cs`). `DamageZoneValues` est dans `RacingGame.Physics.Contracts`.
  - `RaceStateCodec` (Session) va dans `src/RacingGame.Session/Race/`. Son test d'aller-retour (`OpponentState.SameAs`) va dans `tests/RacingGame.Session.Tests`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Race` ;
  - `-Palier architecture` (le graphe, la nouvelle catégorie, les règles RG0001 et AOT).
- **Critère de sortie** :
  - les tests du contrat (livraison datée, FIFO, aucune allocation, débordement compté) passent ;
  - le palier `architecture` passe ;
  - le tableau des modules est à jour.
