# Contrat — relevés de départ (lecture rapide du code, à vérifier avant d'agir)

Noms relatifs à `src/RacingGame.Physics.Headless/`.

## Lancement

- `Program.cs` (~890 lignes, environ 163 fichiers .cs dans le projet) : contrôles exécutés l'un après l'autre par `Run`, `RunTuned`, `RunIsolated` ; variables `RG_ONLY`, `RG_SKIP`, `RG_SHARD`, `RG_LIST` (`CheckFilter.cs`).
- `tools/verify.ps1` porte la parallélisation : lots = `ProcessorCount - 2` borné à 8, répartition par indice modulo ; 4 contrôles longs (70 à 90 s) désignés par fragments codés en dur ; 3 lots par circuit (quatre circuits livrés : `imola_2024`, `sebring`, `daytona`, `long_beach`, plus les circuits de test) ; 9 contrôles isolés comptés à la main (`$expectedIsolated`).
- `$quickSkip` vaut « apprentissage en boucle » alors que le README headless annonce « IA : chrono optimal d'Imola » : vérifier.
- Durée de chaque contrôle affichée entre crochets. Machine de référence : 16 processeurs logiques, SDK 10.0.404.

## Dépendance à l'horloge et à la charge

- Seuils sur du temps mesuré : `PilotLoopScenarios` (p99 du retard ≤ 3 ms), `RealtimeAllocationScenarios` (p99 ≤ 1,0 ms), `TireFlatSpotScenarios.Cost`, `TrackWaterScenarios.Cost`, cadences de `DirectInputRuntimeScenarios` et `FfbRealtimeCadenceBenchmark`.
- `SimulationFaultScenarios` exige un couple nul en moins de 35 ms réels et ne figure pas parmi les `RunIsolated` : candidat à l'instabilité sous charge.
- Mesurent aussi du temps, vérifier si le verdict en dépend : `AdversairesScenarios`, `AeroScenarios`, `ChassisContactScenarios`, `SuspensionIntegrationScenarios`, `TireEmissionScenarios`, `SolverFingerprintScenarios.Measure`, `DynamicsScenarios`.
- Attentes réelles (`Thread.Sleep`, échéances `DateTime.UtcNow`) : `RealtimeLoopScenarios`, `ControlsHostScenarios`, `FfbProcessorCatalogScenarios`, `CabinVibrationScenarios`, `DirectInputRuntimeScenarios`, `NativeHostScenarios*`, `GameHostScenarios`, `FrontiereClientScenarios`, `FrontiereEntreesScenarios`, `FrontiereGommeScenarios` (jusqu'à 60 s), `InputFrontierScenarios`, `RecordingScenarios`, `LinkScenarios`, `PauseScenarios`.
- `FfbRateScenarios` et d'autres horodatent avec `Stopwatch.GetTimestamp` ; d'autres fabriquent déjà des horodatages virtuels (`FfbMeter`, fichier `FfbPurityScenarios.cs` de la classe `FfbPhysicsScenarios`) : modèle à généraliser.

## Dépendance à l'environnement

- Aucun `global.json` ; aucun réglage de culture par défaut ni de compilation à niveaux trouvé dans `src/`.
- Le dossier des véhicules et des circuits dépend des arguments, du dossier courant et du contenu copié à côté du binaire (`RacingGame.Physics.Headless.csproj`) : une copie périmée est possible.
- Dossiers temporaires du système avec GUID ; l'un d'eux est fixe (`rg-native2-catalog`) ; `RACINGGAME_USERDATA` et `APPDATA` modifiés par variables de processus.
- `fingerprints/solver.json` compare des SHA-256 au bit près ; son chemin vient de `CallerFilePath`.
- `RG_SHARD` change quels contrôles partagent un processus : chercher les états statiques (exemples : `CalibrationQss.LoadStage`, `CalibrationBenchSetup.WetnessReferenceMeters`).

## Règles liées

- `AGENTS.md` section « Validation » ; `docs/regles-agents.md` section « Scénarios et seuils » ; README headless sections « Exécuter et diagnostiquer » et « Lots parallèles et contrôles isolés » ; `docs/ARCHITECTURE.md` section « Règles » (déterminisme au bit près).
