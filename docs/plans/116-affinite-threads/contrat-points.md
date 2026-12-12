# Contrat — points d'entrée et rôles

Lu par les prompts 02 à 05. Symboles à retrouver par grep ; un point absent ou renommé se signale dans « Acquis ».

## Déclarations de rôle (prompt 03)

| Méthode | Appel, en première instruction |
|---|---|
| `RealtimePhysicsLoop.PhysicsLoop` (Session) | `ThreadAffinity.Enter(ThreadRole.Simulation)` |
| `OpponentWorkers.WorkerLoop` (Session) | `Enter(OpponentWorker)` |
| `ForceFeedbackRuntime.RunWithoutNativeDevice` (Controls) | `Enter(ForceFeedback)` |
| `DirectInputWheelService.Run` / `.DiscoverDevices` (Controls.DirectInput) | `Enter(DirectInput)` / `Enter(DirectInputDiscovery)` |
| `BackgroundWorker.Loop` (Host, `Presentation/`) | `Enter(Background)` |
| `FmodCoreAudioBackend.ProcessDsp` (Audio.Fmod) | `Enter(Dsp)` (idempotent) |
| `GameHost.Start` (`GameHost.Compose.cs`) | `Enter(Main)` |
| `GameHost.DisposeCore` (`GameHost.cs`) | `if (ThreadAffinity.Current == ThreadRole.Main) ThreadAffinity.Exit();` sous `#if RG_THREAD_CHECKS` |

## Assertions, session et contrôles (prompt 04)

| Méthodes | Rôles admis |
|---|---|
| `RealtimePhysicsLoop.Start`, `Stop`, `SetPaused`, `QueueReset`, `TryReadLatest`, `TakeFailure` | `Main` |
| `ReplayRecorder.Replenish`, `TryTakeCompleted`, `Return` | `Main` |
| `ReplayRecorder.GetCommand`, `Reset` | `Simulation` |
| `OpponentWorkers.RunCluster` | `SimulationOrWorker` |
| `CabinVibrationQueue.TryWrite`, `WiperAudioQueue.TryWrite` | `Simulation` |
| `CabinVibrationQueue.TryRead`, `TryPeek`, `WiperAudioQueue.TryRead`, `TryPeek` | `Dsp` (par `Record`, jamais `Assert`) |
| `DeviceSampleBank.Read` | `Main` |
| `DeviceSampleBank.BeginWrite`, `Device`, `Commit` | `DirectInput \| DirectInputDiscovery` |
| `ForceFeedbackRuntime.Attach`, `Configure`, `SetFocused`, `SetEditing`, `StartTest`, `StopTest` | `Main` |
| `DirectInputWheelService.ReadDevices`, `TryReadPress`, `SetFastAxes` | `Main` |

## Assertions, hôte (prompt 05)

| Méthodes | Rôles admis |
|---|---|
| `GameHost.Tick` (première instruction : `Assert(Main)` puis `ThreadAffinity.ThrowRecorded()`) | `Main` |
| méthodes publiques de `GameHost.Commands.cs` et `GameHost.Photo.cs` | `Main` |
| `ControlsService.RefreshSamples` | `Main` |
| `LinkEndpoint.Update`, `TryRead`, `Send` | `Main` |
| `BackgroundWorker.Run` | `Main` |
| boucle des modules `IHostFeature`, si ce type existe (plan « hôte modulaire » fusionné) | `Main` |

## Élargissement

Un point appelé légitimement depuis un autre rôle (mode hors ligne `RealtimePhysicsLoop.Offline.cs`, rejeu, FFB matériel piloté par le worker DirectInput) : ajouter ce rôle au masque, avec la raison dans un commentaire d'une ligne et dans « Acquis ». Ne jamais retirer l'assertion.

## Scénario « threads : affinité » (cas 1-2 au prompt 01, cas 3-4 au prompt 02)

Fichier `src/RacingGame.Physics.Headless/ThreadAffinityScenarios.cs`, méthode `Verify()`, enregistré dans `Program.cs` : `Run("threads : affinité", ThreadAffinityScenarios.Verify);`. Chaque cas tourne sur un `Thread` dédié (joint, exception rapportée au lanceur). Cas :

1. `ThreadAffinity.ChecksEnabled` faux → échec « RG_THREAD_CHECKS absent ».
2. Utilitaire : thread `None` → `Assert(Main)` passe ; `Enter(Simulation)` puis `Assert(Main)` lève ; `Assert(SimulationOrWorker)` passe ; `Enter(Main)` après `Enter(Simulation)` lève ; `Exit` puis `Enter(Main)` passe ; `Record(Main)` depuis `Simulation` ne lève pas, puis `ThrowRecorded()` lève une fois, puis plus.
3. Un cas négatif par rôle, sur un vrai point (attendre `ThreadAffinityException`) : `Simulation` → `ReplayRecorder.TryTakeCompleted` ; `Main` → `ReplayRecorder.GetCommand` ; `OpponentWorker` → `ReplayRecorder.Replenish` ; `ForceFeedback` → `ReplayRecorder.Reset` ; `DirectInput` et `DirectInputDiscovery` → `DeviceSampleBank.Read` ; `Background` → `CabinVibrationQueue.TryWrite` ; `Dsp` → `CabinVibrationQueue.TryWrite`. `ReplayRecorder` enveloppe une source triviale locale au scénario (classe privée `IDriverCommandSource` qui rend `default`).
4. Un cas `Dsp` positif par `Record` : thread `Simulation` → `CabinVibrationQueue.TryRead` ne lève pas, puis `ThrowRecorded()` lève.
