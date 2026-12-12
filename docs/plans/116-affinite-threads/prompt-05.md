# Prompt 05 — Assertions de l'hôte

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : poser les assertions du tableau « Assertions, hôte », dont `ThreadAffinity.ThrowRecorded()` en tête de `GameHost.Tick` (relève des violations DSP). Si `IHostFeature` existe dans `src/RacingGame.Host` (grep), ajouter `Assert(Main)` une fois avant la boucle qui appelle les modules, pas dans chaque module.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (`Tick`), `src/RacingGame.Host/GameHost.Commands.cs`, `src/RacingGame.Host/GameHost.Photo.cs`, `src/RacingGame.Host/ControlsService.cs` (`RefreshSamples`), `src/RacingGame.Host/Link/LinkEndpoint.cs` (`Update`, `TryRead`, `Send`), `src/RacingGame.Host/Presentation/BackgroundWorker.cs` (`Run`).
- Contraintes : rien dans le contrat de frontière (`RacingGame.Host.Contract`) ni dans les clients ; aucune allocation ajoutée dans `Tick` ; ne pas modifier `ThreadAffinityScenarios.cs` ni les scénarios « 0 octet par Tick » (`ContratHoteScenarios`, `ControlsHostScenarios`).
- Scénarios d'itération : `RG_ONLY=threads : affinité|ContratHote|ControlsHost|Link|Replay|Photo|architecture`.
- Critère de sortie : tous ces scénarios verts, cas 3-4 compris ; Acquis : élargissements faits ou « aucun », présence ou non de `IHostFeature`.
