# Prompt 12 — Contrat launcher et lancement de course rapide

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-course-rapide.md](contrat-course-rapide.md), [contrat-course.md](contrat-course.md).

- Objectif : types du launcher (`QuickRaceSetup`, `QuickRaceOpponent`, `QuickRaceLimits`, `VehicleOption.Id`, `StageOption.IsLoop`, `StageOption.AiVehicleIds`), `LaunchQuickRace` et `LastQuickRace`, côté hôte la construction de la `SessionRequest` (v2, `Race`) et sa composition (`RaceSettings`, `GridSpawns.Race`, noms de `RaceInfo`). La page arrive au prompt 13.
- Fichiers de départ : `src/RacingGame.Host.Contract.Launcher/HostCatalogData.cs`, `HostLauncher.cs` (~30-43), `ILauncherFactory.cs` (~77-82), `src/RacingGame.Host/Session/EngineSession.cs` (`Launch` ~132-170), `src/RacingGame.Host/Options/OptionCatalog.Session.cs` (`BuildRequest` ~102, `IdOf`), `src/RacingGame.Host/GameHost.Compose.cs` (`OpponentRequests` ~233, grille ~101).
- Scénarios : « course rapide : requête » (setup → requête v2 → `HostOptions` : forces, tours, place, graine conservés) ; « course rapide : catalogue » (`IsLoop` vrai pour les 5 circuits, `AiVehicleIds` = fichiers `Ok`) ; « course rapide : composition » (session composée : grille au bon emplacement, `RaceInfo.IsRace`) ; « frontière : launcher », « architecture », « contrat d'hôte » restent verts.
- Scénarios d'itération : `RG_ONLY=course rapide|frontière : launcher|architecture|contrat d'hôte`.
- Critère de sortie : scénarios verts, build sans `RG1003`/`RG1005`.
