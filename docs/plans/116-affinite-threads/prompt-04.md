# Prompt 04 — Assertions de la session et des contrôles

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : poser `ThreadAffinity.Assert` (ou `Record` pour `Dsp`) en première instruction de chaque méthode du tableau « Assertions, session et contrôles », avec les rôles admis du contrat. Appliquer la règle « Élargissement » quand un chemin légitime appelle un point depuis un autre rôle.
- Fichiers de départ : `src/RacingGame.Session/RealtimePhysicsLoop.cs` et `RealtimePhysicsLoop.Offline.cs`, `src/RacingGame.Session/Replay/ReplayRecorder.cs`, `src/RacingGame.Session/OpponentWorkers.cs` (`RunCluster`), `src/RacingGame.Session/CabinVibration.cs` (`CabinVibrationQueue`), `src/RacingGame.Session/WiperAudio.cs` (`WiperAudioQueue`), `src/RacingGame.Controls/DeviceSampleBank.cs`, `src/RacingGame.Controls/ForceFeedbackRuntime.cs`, `src/RacingGame.Controls.DirectInput/DirectInputWheelService.cs`.
- Contraintes : membres à expression (`=> …`) convertis en bloc seulement si nécessaire ; aucune allocation ; ne pas modifier `ThreadAffinityScenarios.cs`, `RealtimeAllocationScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=threads : affinité|Realtime|Replay|Opponent|ForceFeedback|CabinVibration|Wiper|Controls`.
- Critère de sortie : ces scénarios verts, cas 3-4 de « threads : affinité » compris (ils n'utilisent que la session et les contrôles) ; Acquis : élargissements faits (méthode, rôle ajouté, raison).
