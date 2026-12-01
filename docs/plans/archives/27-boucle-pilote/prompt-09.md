# Prompt 09 — Mesure des allocations et du pire cas

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-allocations.md](contrat-allocations.md).

- **Objectif et périmètre** : section « Mesure » du contrat : métriques d'allocation et p99 de la boucle, compteur du worker FFB, trois scénarios isolés. Aucune correction d'allocation ici.
- **Fichiers de départ** :
  - `src/RacingGame.Session/RealtimeLoopMetrics.cs` : struct l.17-21, `Record` l.40-60, `Snapshot` l.72 ;
  - `src/RacingGame.Session/RealtimePhysicsLoop.cs` : `PhysicsLoop` l.186-255 ;
  - `src/RacingGame.Controls/ForceFeedbackRuntime.cs` : `RunWithoutNativeDevice` ~l.101-123, `Tick` ~l.143-214 ;
  - `src/RacingGame.Physics.Headless/GameHostScenarios.cs` ~l.101-106, `DirectInputRuntimeScenarios.cs` l.16-61, `RealtimeLoopScenarios.cs` ~l.191-195 ;
  - `tools/verify.ps1` : `$expectedIsolated` ~l.128-135 (ajouter les 3 contrôles).
- Consommateurs de `RealtimeLoopMetrics` à garder compilables : `src/RacingGame.Host/ControlsService.cs` l.120, `src/RacingGame.Client/Gameplay/ForceFeedbackPanel.cs` l.280.
- **Scénarios d'itération** : `RG_ONLY=temps réel :` ; fin de prompt : headless complet. Les échecs d'allocation attendus sont signalés comme tels, avec les octets mesurés, et ne bloquent pas le prompt.
- **Critère de sortie** : scénarios présents et exécutés ; « Acquis » donne les octets par fenêtre (simulation), l'évolution de `WorkerAllocatedBytes`, et le p99 mesuré.
