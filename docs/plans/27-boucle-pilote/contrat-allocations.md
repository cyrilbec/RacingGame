# Contrat — allocations et pire cas

Lu par les prompts 09 et 10.

## Mesure (prompt 09)

- **`RealtimeLoopMetrics`** (`RealtimeLoopMetrics.cs:17-21`) reçoit deux champs :
  - `long AllocatedBytes` : somme, sur la fenêtre, des écarts `GC.GetAllocatedBytesForCurrentThread()` pris dans `PhysicsLoop` avant `AdvanceBatch` (~l.227) et après `_metrics.Record` (~l.247) ;
  - `float P99LatenessMs`.
  - `Record` prend un paramètre `long allocatedBytes` de plus.
  - Le p99 vient d'un histogramme préalloué de 101 classes de 0,1 ms (la dernière reçoit tout ≥ 10 ms). Il est remis à zéro avec la fenêtre et calculé dans `Snapshot`.
- **`ForceFeedbackRuntime`** (`src/RacingGame.Controls/ForceFeedbackRuntime.cs`) : `public long WorkerAllocatedBytes`, cumul `Volatile` des écarts mesurés autour de chaque cycle de `RunWithoutNativeDevice` (~l.101-123) et du rappel `_tickFeedback` du worker DirectInput.
- **Scénarios** (`RunIsolated`) :
  - `temps réel : zéro allocation sur le thread de simulation (session complète)` : `GameHost` headless, comme dans `GameHostScenarios.cs` ~l.101, avec Porsche 992 GT3 R, pluie (essuie-glaces actifs), traces de pneus et vibrations configurées. 2 s de chauffe, puis 5 s : `AllocatedBytes == 0` sur chaque fenêtre.
  - `temps réel : zéro allocation du worker FFB` : `ForceFeedbackRuntime` sans matériel, comme `DirectInputRuntimeScenarios.VerifySimulatedLifecycle`. Après 0,5 s, `WorkerAllocatedBytes` ne bouge plus pendant 2 s.
  - `temps réel : pire cas du retard à 1 000 Hz` : 3 s, `P99LatenessMs ≤ 1,0` et 0 lot abandonné.
- Ces scénarios peuvent échouer à la fin du prompt 09 : les chiffres mesurés vont dans « Acquis ». Le prompt 10 les fait passer, sans toucher aux seuils.

## Corrections (prompt 10)

- **`DeviceSampleBank`** (`RacingGame.Controls`, nouveau) :
  - 3 jeux préalloués de `DeviceSample[]`, chaque jeu avec un `Dictionary<InputElementId, float>` par périphérique, mis à jour en place (clés existantes) ;
  - publication de l'indice de jeu par `Volatile` ; un jeu n'est réécrit que si le lecteur ne le tient pas (protocole du `TripleBuffer`) ;
  - réallocation seulement quand la liste des périphériques change.
  - `DirectInputWheelService.Poll` (~l.394-398) et `PublishSample` (~l.401) l'utilisent ; `ReadDevices` rend le jeu courant.
  - Scénario `contrôles : banque d'échantillons sans allocation` : 0 octet sur 10 000 publications à périphériques constants.
- **Autres allocations** révélées au prompt 09 (`ForceFeedbackRuntime.Tick`, session) : corrigées à la source, par préallocation ou suppression des chaînes et de LINQ sur le chemin chaud.
- **GC** : `GameHost.Start` mémorise `GCSettings.LatencyMode` et passe en `GCLatencyMode.SustainedLowLatency` ; `Dispose` restaure la valeur.
