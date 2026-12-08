# Prompt 06 — Bloc `SkyView` dans la vue commune

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-vue-ciel.md](contrat-vue-ciel.md).

- Objectif : `SkyView` dans `RacingGame.Host.Contract`, champ `FrameView.Sky`, version 17, en-tête natif régénéré, `SkyPublisher` dans l'hôte, scénarios `SkyViewScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.cs` (l.165-248, `CurrentVersion` l.168) ; `src/RacingGame.Host/WeatherPublisher.cs` (modèle d'`IFramePublisher`) ; `src/RacingGame.Host/GameHost.Tick.cs` (l.19-47, liste des publications) ; `src/RacingGame.Host/GameHost.Compose.cs` (construction) ; `src/RacingGame.HeaderGenerator` (`--write`, `--check`).
- Types du Frontend à utiliser : `SiteData`, `SiteClock`, `SolarEphemeris`, `SkyGeometry`, `SkyLightModel` (prompts 03 et 04), réglage `HostSettings.Time` (prompt 05).
- Si `src/RacingGame.Host/README.md` liste les blocs de la vue, ajouter `Sky` ; `docs/ARCHITECTURE.md` : rien.
- Frontière : les champs ne sont pas encore lus par les clients ; ne pas mettre les scénarios de frontière dans `RG_ONLY` et ne déclarer **aucune** exception de frontière.
- Scénarios d'itération : `RG_ONLY=vue du ciel|ciel :|en-tête`.
- Critère de sortie : ces contrôles verts, `--check` du générateur vert.
