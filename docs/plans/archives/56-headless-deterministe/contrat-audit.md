# Contrat — audit des contrôles et actions

Lu par les prompts 02 à 06. Fichiers relatifs à `src/RacingGame.Physics.Headless/` ; lignes ~ au commit du prompt 01. Chaque ligne dit quoi faire ; ce qui n'y figure pas est déjà déterministe ou traité.

## Fait au prompt 01 (modèles à suivre)

Boucle temps réel (`RealtimeLoopScenarios` : reset, pause, rattrapage, fenêtre de cadence, 2 000 Hz, fréquences configurées, échelle de temps) et chrono optimal (`OptimalLapScenarios`, `TireTargetSheetScenarios`) en temps virtuel ; 2 000 Hz réel au banc ; doublon « rejeu de la spéciale indépendant de la cadence de lecture » retiré (couvert par `imola_2024 : franchissements…`).

## Prompt 02 — boucle, FFB, pilote

| Fichier | Lignes | Action |
|---|---|---|
| `SimulationFaultScenarios.cs` `InjectedNan` | 31-68 | boucle `VirtualClock(free: true)` ; horodatages du processeur FFB pris sur l'horloge ; « couple nul en moins de 35 ms » en temps virtuel, même seuil ; `Sleep` → `Until` |
| `SimulationFaultScenarios.cs` `PublishedByHost` | 86-119 | `HostOptions.LoopOptions` avec horloge libre ; attente par `Until` |
| `DirectInputRuntimeScenarios.cs` `VerifySimulatedLifecycle` | 30-35, 54 | échéance de 250 ms → `Until(état)` ; horodatage ligne 54 synthétique |
| `FfbRateScenarios.cs` | 75, 105-118, 143 | `Stopwatch.GetTimestamp()` → horodatages synthétiques réguliers |
| `FfbProcessorCatalogScenarios.cs` `VerifyInjected` | 58-65 | échéances + `Sleep(50)` → `Until(état)` |
| `CabinVibrationScenarios.cs` | 136-145 | boucle de 0,6 s réelle → nombre de pas fixé ou `Until` |
| `PilotLoopScenarios.cs` `FastAxisPriorities` | 252, 287 | `Now()` = `VirtualClock` ; `driver.Clock` = la même horloge (fraîcheur 20 ms en temps virtuel) |
| `RealtimeAllocationScenarios.cs` | 1-130 | **séparer** : 0 allocation du fil de simulation, du travailleur FFB, du support capot = contrôles bloquants en temps virtuel (libellés `temps réel : zéro allocation …` conservés, assertion `== 0` inchangée) ; p99 du retard ≤ 1,0 ms (`WorstCaseLateness`) reste au banc |

## Prompt 03 — hôte et frontière

`GameHostScenarios.cs` 78-93 ; `FrontiereClientScenarios.cs` 93, 157, 252-267 ; `FrontiereEntreesScenarios.cs` 287-288 ; `FrontiereGommeScenarios.cs` 101-133 (attente jusqu'à 60 s) ; `InputFrontierScenarios.cs` 83-101 ; `RecordingScenarios.cs` 185-187 ; `PauseScenarios.cs` 54. Pas des images par `Thread.Sleep` → image = `host.Tick` + `clock.Run(dt)` ; attentes d'un état → `Until`. Production (points d'injection seulement) : `src/RacingGame.Host/GameHost.Presentation.cs` ~50 (télémétrie 20 Hz) et `GameHost.Recording.cs` ~87 (`DateTime.Now` dans un nom de fichier : nom affiché sur une ligne `~` ou horloge injectée).

## Prompt 04 — natif, liaison, contrôles

`NativeHostScenarios.cs` 32, 50, 192 (catalogue dans le dossier temporaire racine → dossier unique), 278 ; `NativeHostScenarios.Api2.cs` 96 (dossier fixe `rg-native2-catalog` → dossier unique), 235, 323-330, 388 ; `LinkScenarios.cs` 323-327 ; `ControlsHostScenarios.cs` 283 (`Sleep(900)`), 326, 349. Production : `src/RacingGame.Host/ControlsService.cs` ~452, ~483 (horodatage des appuis) et `src/RacingGame.Host.Native/NativeHost.cs` ~87, par injection seulement.

## Prompt 05 — bancs et sorties propres à la machine

| Contrôle (fichier) | Action |
|---|---|
| `émissions : coût à 4 000 Hz` (`TireEmissionScenarios.Cost`, seuil 3 %) | banc |
| `pare-brise simulé : budget` (`WindscreenDropScenarios.Budget`, ≤ 2,5 ms) | 0 octet reste bloquant ; ms par appel = banc |
| `adversaires : coût par voiture`, `charge à 31 adversaires`, `charge sur circuit` (`AdversairesScenarios` 190-276) | allocations (`bytes <= baselineBytes`, `== 0`) restent bloquantes ; µs, % du budget, `ParallelOpponentSteps/SerialOpponentSteps` sur lignes `~` |
| `AeroScenarios` 247-257, `ChassisContactScenarios` 306-338, `SolverFingerprintScenarios` 198-204, `SuspensionIntegrationScenarios` 447-449, `DynamicsScenarios` 14-45 | durées, p50/p99, µs : lignes `~` ; assertions d'allocation inchangées |
| bancs existants (`TrackWaterScenarios.Cost`, `TireFlatSpotScenarios.Cost`, `PilotLoopScenarios.AxisDelay*`, `RealtimeAllocationScenarios.WorstCaseLateness`, `DirectInputRuntimeScenarios.DefaultRealtimeRates`, `RealtimeFfbRate`, `RealtimeLoopScenarios.Physics2000HzRealtime`) | corps déplacés dans des types `…Bench` (règle de la garde, prompt 07), libellés inchangés |

Toute autre sortie dont la valeur dépend de la machine (nombre de processeurs, de fils, chemin temporaire, horodatage) : ligne `~`.

## Prompt 06 — contrôles les plus longs (passe de référence au repos, séquentielle)

| s | Contrôle |
|---|---|
| 82,4 | adversaires parallèles : identiques au bit à la série (31 adversaires IA, circuit, gomme et eau sous pluie…) |
| 64,0 | IA mouillée : Imola I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau |
| 60,9 | IA : chrono optimal d'Imola (ligne au chrono, apprentissage en boucle fermée…) |
| 55,0 | calibrage réel : porsche_992_gt3_cup : wet |
| 48,5 | pneus pluie : composés par nom, grip sous I 50 et sur le sec, fenêtre de température, aquaplanage à 1,5 mm |
| 30,2 | fiche cible comportementale : g latéral établi, freinage 250 à 80 km/h, tour d'Imola |
| 29,5 | adversaires : charge sur circuit (…sans seuil) |
| 24,8 | IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget… |
| 22,8 | frontière : champs consommés |
| 17,4 | gomme Imola : carte de référence et distribution |
| 15,7 / 11,4 / 9,5 | banc réel : porsche_992_gt3_cup / 2024_porsche_992_gt3_r / mercedes_amg_gt3 |
| 15,3 / 14,0 | IA : chrono optimal en limites strictes / sur l'ovale |
| 13,9 / 12,7 / 10,3 / 8,4 | calibrage réel : gt3_r wet / amg wet / cup dry / gt3_r dry |
| 13,3 | banc de limite : déterminisme, pneu synthétique, signes et mesures finies |
| 10,1 | hôte : adversaires IA roulent |
| 9,3 | adversaires : grille IA |
