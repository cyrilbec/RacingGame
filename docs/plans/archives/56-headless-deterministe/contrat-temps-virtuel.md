# Contrat — temps virtuel des contrôles

Lu par les prompts 02, 03, 04. Codé au prompt 01 ; un prompt peut ajouter, pas renommer.

## Points d'injection (production, déjà en place)

| Type | Membre | Défaut |
|---|---|---|
| `RealtimeLoopOptions` (`src/RacingGame.Session/RealtimePhysicsLoop.cs`) | `TimeProvider? Clock` (dernier paramètre) | `session.Clock` |
| `RealtimePhysicsLoop` | `TimeProvider Clock` (lecture) ; `bool IsParked` (vrai quand la boucle en pause attend) | — |
| `PhysicsSession` | `internal TimeProvider Clock` (horodatage du couple) ; la boucle y recopie son horloge | `TimeProvider.System` |
| `ConfiguredDriver` (`Session/Driving`) | `internal TimeProvider Clock` (âge des axes rapides) | `TimeProvider.System` |
| `OptimalLapOptions` (`src/RacingGame.AI/OptimalLapSearch.cs`) | `TimeProvider? Clock` (budget `MaxSeconds`, `ElapsedSeconds`) | horloge réelle |
| `ForceFeedbackRuntime.Tick` | horodate avec `Loop.Clock` quand une boucle existe | `Stopwatch` |
| `HostOptions` (`src/RacingGame.Host/HostOptions.cs`) | `internal RealtimeLoopOptions? LoopOptions` (remplace les réglages de l'utilisateur) | réglages lus |
| `IDeadlineWaiter` (`src/RacingGame.Session/IDeadlineWaiter.cs`) | `void WaitUntil(long deadline)` : une horloge qui l'implémente sert elle-même les échéances de la boucle | `MonotonicDeadlineWaiter` |

Nouveau point d'injection : seulement de cette forme (propriété `internal` ou paramètre optionnel, défaut = comportement actuel), 0 allocation dans le pas, comportement réel inchangé. Exemples attendus : `GameHost.Presentation.cs` (~l. 50, cadence de télémétrie 20 Hz) et `ControlsService.cs` (~l. 452, 483, horodatage des appuis) lisent l'horloge de la boucle quand elle existe.

## Horloges du banc (`src/RacingGame.Physics.Headless/VirtualClock.cs`)

- `new VirtualClock()` : figée ; ne bouge que par `Consume`, `RunUntil`, `Run`.
- `new VirtualClock(free: true)` : chaque échéance est servie aussitôt ; la boucle tourne sans frein. Le contrôle attend un **état** avec `HeadlessEnvironment.Until(() => condition, "message")`.
- Pas à pas : `clock.Run(secondes, waiters = 1)` sert toutes les échéances jusqu'à la date, puis rend la main quand `waiters` fils attendent l'échéance suivante : la boucle a fait exactement les lots dus. `clock.Release()` **avant** `Stop`/`Dispose`/`SetPaused` d'une boucle pas à pas.
- `clock.Consume(clock.Ticks(s))` : temps consommé par le calcul (simule un blocage). `Ticks`, `Seconds`, `ElapsedSeconds`, `Origin`.
- `new SteppingClock(pas)` : avance de `pas` secondes à chaque lecture ; un budget en durée s'épuise après un nombre de lectures connu.
- Horodatages synthétiques sans boucle : `stamp = tick * Stopwatch.Frequency / hz` (modèle `FfbMeter.cs` l. 34).

## Recettes

| Avant | Après |
|---|---|
| `Thread.Sleep(n)` puis assertion | `clock.Run(n)` (pas à pas) ou `Until(état)` (libre) |
| boucle `while (DateTime.UtcNow < limite)` | `HeadlessEnvironment.Until(condition, message)` |
| `Stopwatch.GetTimestamp()` passé à un processeur FFB | horodatage synthétique ou `clock.GetTimestamp()` |
| « moins de 35 ms réels » | même seuil en temps virtuel (`clock.Seconds(t1 - t0)`), mesuré sur l'horloge injectée |
| cadence réellement tenue (pas/s, retard p99, µs par pas) | `Bench(...)` aux mêmes seuils, plus un contrôle bloquant de la logique en temps virtuel |
| hôte (`GameHost`) qui doit avancer | `HostOptions { LoopOptions = new RealtimeLoopOptions(HighPriority: false, Clock: clock) }` ; une image client = `host.Tick(dt, ref view)` puis `clock.Run(dt)` |

Exemples complets : `RealtimeLoopScenarios.cs` (`ResetAndStop`, `PauseAndResume`, `CatchUpAfterLongStall`, `MetricsReadsKeepCompletedWindow`, `Measure2000Hz`, `TimeScaleKeepsStepsAndResults`) et `OptimalLapScenarios.cs` (`Timeless`, `SteppingClock`).

## Pièges

- Les travailleurs FFB, DirectInput (`CadenceTimer`) et adversaires (travailleurs adversaires) restent cadencés en temps réel : un contrôle bloquant n'affirme pas un nombre de leurs ticks ; il attend un état (`Until`). Ce qui compte des ticks va au banc.
- Une boucle pas à pas bloquée dans `WaitUntil` ne s'arrête qu'après `Release()`.
- `HostOptions.LoopOptions` court-circuite `LoadLoopOptions` (priorité, affinité de l'utilisateur) : un contrôle qui vérifie ces réglages lit `GameHost` sans horloge injectée ou vérifie la configuration seule.
- Toute valeur mesurée en temps réel encore affichée : ligne préfixée `~` (voir `contrat-lanceur.md`).
