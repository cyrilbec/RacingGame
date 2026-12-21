# Prompt 08 — Options : niveau des IA dans le launcher et le serveur dédié

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-pilotes.md](contrat-pilotes.md) (§ 7).

- **Objectif.**
  - `session.aiLevel` dans le launcher, jusqu'à `HostOptions.AiLevel`, modes local et Héberger.
  - Clés `aiLevel`, `aiSeed` et `aiCache` de `server.json`, passées à `AiRoster` et `AiLineSource` dans `DedicatedServer.Create`.
  - Aide et README.
- **Fichiers de départ.**
  - `src/RacingGame.Host/Options/OptionCatalog.Session.cs`. Copier le chemin complet de `session.aiPipeline` : champ, `Add`, requête.
  - `src/RacingGame.Host/HostOptionsMapping.cs`, ainsi que le type de requête de session que l'on retrouve par grep sur `AiPipeline`.
  - `src/RacingGame.Launcher/OptionHelp.cs`.
  - `src/RacingGame.Race.Dedicated/ServerConfig.cs` (`Known`, analyse des clés) et `DedicatedServer.cs`.
  - `src/RacingGame.Race.Dedicated/README.md`.
- **Tests.**
  - Le test d'options existant qui couvre `session.aiPipeline` reçoit un cas `aiLevel` : bornes et valeur par défaut. Le retrouver par grep sur `aiPipeline` dans `tests/`.
  - Un test de `ServerConfig` lit les trois clés et refuse `aiLevel` = 101.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only Options` ;
  - `-Only ServerConfig` ;
  - `-Palier unit,architecture`.
- **Critère de sortie.** Les tests passent, et l'option apparaît dans la page Partie quand le nombre d'adversaires est supérieur à 0.
