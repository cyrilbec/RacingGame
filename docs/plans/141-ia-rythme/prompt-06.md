# Prompt 06 — Résolution des lignes, grille d'IA, IA branchées dans le jeu et le serveur dédié

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ligne.md](contrat-ligne.md) (§ 2, 3 et 5), [contrat-pilotes.md](contrat-pilotes.md) (§ 5), [contrat-scenarios.md](contrat-scenarios.md) (S9, S10).

- **Objectif.**
  - `AiLineSource` (§ 5 de la ligne) et `AiRoster` (§ 5 des pilotes).
  - Branchement dans `GameHost.AiOpponentFactory` : les IA locales roulent enfin. Branchement aussi dans `DedicatedServer.Create`.
  - Nouvelles options `HostOptions.AiLevel` et `AiLineCacheDirectory`.
  - Écrire S9 et S10.
- **Fichiers de départ.**
  - `src/RacingGame.Host/GameHost.Compose.cs` (`AiOpponentFactory`, `OpponentPace`, `OpponentRequests`) et `src/RacingGame.Host/GameHost.cs` (chargement des véhicules adverses, journal de l'hôte).
  - `src/RacingGame.Host/HostOptions.cs` (`OpponentCapability`, `OpponentDriverFactory`).
  - `src/RacingGame.Race.Dedicated/DedicatedServer.cs` (`Create`).
  - `src/RacingGame.Race.Server/LocalRaceComposer.cs` (`ComposeAi`) : vérifier que le mode Héberger passe par la même fabrique.
  - `src/RacingGame.AI/LineOptimizer.cs` (`Optimize`) et `LearnedLine.cs`.
- **Règles.**
  - Avec `OpponentCapability` renseignée (harnais), le comportement reste identique au bit près : les tests `Frontiere*` et `HoteReference` passent inchangés.
  - Un test existant qui supposait des adversaires immobiles par défaut reçoit explicitement `OpponentDriverFactory = _ => new ParkedDriver()` dans sa mise en place. Ses seuils ne changent pas, et la liste de ces tests va au compte rendu.
  - Aucune entrée-sortie dans le pas : la résolution a lieu à la composition.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only AiLineSource` ;
  - `-Only LesIaRoulent` ;
  - `-Palier unit -Only Host` ;
  - `-Palier unit,architecture`.
- **Critère de sortie.**
  - S9 et S10 passent.
  - Le compte rendu donne :
    - la durée du chargement à Sebring avec 3 IA, ligne du contenu ;
    - la durée d'un repli calculé sur l'ovale ;
    - les tests qui ont reçu un pilote garé explicite.
