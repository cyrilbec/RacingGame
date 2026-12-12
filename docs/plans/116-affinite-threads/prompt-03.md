# Prompt 03 — Déclaration des rôles au démarrage des threads

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : poser les appels du tableau « Déclarations de rôle » du contrat, et rien d'autre. `using RacingGame.Session.Threading;` là où il manque.
- Fichiers de départ : `src/RacingGame.Session/RealtimePhysicsLoop.cs` (`PhysicsLoop`), `src/RacingGame.Session/OpponentWorkers.cs` (`WorkerLoop`), `src/RacingGame.Controls/ForceFeedbackRuntime.cs` (`RunWithoutNativeDevice`), `src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs` (`Run`, `DiscoverDevices`), `src/RacingGame.Host/Presentation/BackgroundWorker.cs` (`Loop`), `src/RacingGame.Audio.Fmod/FmodCoreAudioBackend.cs` (`ProcessDsp`), `src/RacingGame.Host/GameHost.Compose.cs` (`Start`), `src/RacingGame.Host/GameHost.cs` (`DisposeCore`).
- Contraintes : aucune allocation ajoutée ; rien dans `PhysicsSession.Step` ni dans le solveur ; ne pas modifier `ThreadAffinityScenarios.cs`.
- Si un thread de lanceur headless lève « rôle déjà déclaré » (un `GameHost` démarré deux fois sur le même thread sans `Dispose`) : rapporter le scénario fautif dans le compte rendu ; corriger côté hôte seulement si c'est un oubli de `Dispose` évident, sinon `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=threads : affinité|Realtime|ContratHote|Opponent|ForceFeedback`.
- Critère de sortie : ces scénarios verts sauf les cas 3-4 de « threads : affinité » encore rouges ; Acquis : points posés, point manquant ou renommé.
