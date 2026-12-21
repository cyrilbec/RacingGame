# Prompt 03 — Progression, tours, arrivée et classement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-directeur.md](contrat-directeur.md) (sections « Progression et tours », « Repères et écarts », « Classement », « Arrivée », « Message de classement »).

- **Objectif** : le directeur suit la progression de chaque voiture, compte les tours, donne le damier et les arrivées, tient le classement en direct et le classement final, et publie `StandingsMessage` par la connexion.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceDirector.cs`, `RaceServer.cs` (`AdvanceStep`, `OnCarState`), `AiWorld.cs` (`PostStates`) ;
  - `src/RacingGame.Race.Protocol/Messages.cs`, `InMemoryRaceLink.cs` (`Kind`, `Direction.Post`, `Drain`), `TrackEffects.cs` (`TrackEffectsPool`, modèle du pool) ;
  - `src/RacingGame.Session/StageCourse.cs` (`Road`, `StartStation`), `src/RacingGame.Physics/Track/RoadAlignment.cs` (`Project`, `Length`, `IsLoop`) ;
  - les sinks existants (`RemoteCarSet`, `ReplayRaceConnection`) pour `OnStandings` vide.
- **Tests** : `tests/RacingGame.Race.Tests/RaceProgressTests.cs` et `RaceStandingsTests.cs` : chaque cas numérique du contrat, recul sur la ligne, classement final avec pénalités injectées, tri sans allocation.
- **Règles** :
  - Tableaux des repères et indices alloués à la configuration, jamais dans le pas ; aucun `Dictionary` ni LINQ dans le pas.
  - Partie libre : aucun message de classement, références inchangées.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Race` ;
  - `-Palier reference -Only CourseConforme` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.
