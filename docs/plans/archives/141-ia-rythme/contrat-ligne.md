# Contrat — ligne apprise : relais, format, capacité, outil, résolution

Lu par les prompts 01 (§ 1 et 6), 02 (§ 1 à 4), 03 (§ 2 et 4), 06 (§ 2, 3 et 5). Un prompt peut ajouter un membre, jamais en renommer un.

## 1. Modèle des adversaires et relais (prompt 01)

- **`LapRunOptions.OpponentModel`** (`bool`, valeur par défaut `false`).
  - À `true`, `LapSimulation` construit le solveur et cadence la session comme le fait `RaceComposition` pour un adversaire :
    - `SimulationSetup` avec `BrushElements = PhysicsModelRevision.OpponentElementCount` ;
    - pas de 1/`PhysicsModelRevision.OpponentHz` s.
  - Retrouver le réglage de la fréquence par grep sur `RaceComposition` et `OpponentScheduler`.
  - À `false`, la sortie reste identique au bit près : `AiOptimalReplayTests` et `TourOptimalScenarios` passent sans changement.
- **`LapSimulation.RunStint`**, qui rend un `StintRun` :
  - signature : `RunStint(StageSetup stage, in VehicleSpecs specs, AiDriver driver, int warmupLaps, int laps, LapRunOptions? options = null, TrackRubberState? rubber = null, TrackWaterState? water = null)` ;
  - fonctionnement : `warmupLaps` tours d'échauffement, puis `laps` tours lancés, chacun chronométré de ligne à ligne. On réarme le chrono à chaque `LoopsCompleted`, comme le fait `Run` pour le tour retenu ;
  - perte de contrôle : mêmes règles que `Run` (`FailureOffLineMeters` après `FailureGraceMeters`, tête-à-queue, temps dépassé). Le relais s'arrête au premier échec ;
  - durée maximale : `MaxSimulatedSeconds` × (`warmupLaps` + `laps`).
- **`StintRun`** (record) :

| Membre | Type | Sens |
|---|---|---|
| `LapSeconds` | `IReadOnlyList<double>` | Tours lancés achevés, dans l'ordre. |
| `Lost` | `bool` | Le relais a été perdu. |
| `LostAtLap` | `int` | Indice du tour perdu, échauffement compris ; −1 sans perte. |
| `LossReason` | `string?` | `"offline"`, `"spin"` ou `"timeout"`. |
| `MaxOffLineMeters` | `float` | Plus grand écart à la ligne, sur les tours lancés. |
| `LimitExcessLaps` | `int` | Tours lancés hors limites, selon `LimitToleranceMeters`. |

## 2. Format `LearnedLine` (prompt 02)

- **Emplacement.**
  - Fichiers `src/RacingGame.AI/LearnedLine.cs` et `LearnedLineFile.cs` ; sérialisation par source générée, comme `OptimalTrajectoryJsonContext`.
  - Chemin du fichier : `content/stages/<circuit>/ai/<véhicule>.line.json`.
- **Champs du record `LearnedLine`** (`required` sauf indication) :

| Champ | Type | Sens |
|---|---|---|
| `SchemaVersion` | `int` (1) | Version du format. |
| `StageId`, `VehicleId` | `string` | Couple voiture et circuit. |
| `SourceHash` | `string` | `OptimalTrajectoryFile.ComputeSourceHash(vehicle.json, stage.json)`. |
| `ModelSignature` | `string` | `PhysicsModelSignature.Build([new PhysicsModelCar(id, PhysicsModelConfiguration.RevisionOf(configuration.Physics))])`, comme dans `TourOptimalScenarios.VerifyUpToDate`. |
| `Learned` | `bool` | Vrai pour une recherche `Learning`, faux pour un repli (§ 5). |
| `Limits` | `TrackLimits` | Règle du couloir (`Curbs`). |
| `NodeCount` | `int` | Nœuds du couloir. Le couloir rebâti doit en avoir autant. |
| `LineOffsetsMeters`, `SpeedScale` | `float[]` | Un élément par nœud. |
| `Pace` | `float` | Rythme validé, marge comprise. |
| `SearchPace` | `float` | Rythme rendu par la recherche, avant la marge. |
| `WarmupLaps` | `int` | Tours d'échauffement du tour retenu. |
| `Capability` | `DriverCapability` | Capacité mesurée (§ 3). |
| `SearchLapSeconds` | `double` | `OptimalLapResult.LapSeconds`, ou 0 pour un repli. |
| `RegularLapSeconds` | `double` | `OptimalLapResult.RegularSeconds`, ou 0. |
| `Iterations` | `int` | Itérations de la recherche. |
| `ValidationLapSeconds` | `double[]` | Les 5 tours lancés de validation, ou vide. |

- **API de `LearnedLineFile`.**
  - `PathFor(string stagesDirectory, string stageId, string vehicleId)`, `Load(string path)` et `Save(string path, LearnedLine line)`. `Save` crée le dossier et écrit les flottants en aller-retour exact.
  - `LineStatus Check(LearnedLine line, StageSetup stage, in VehicleSpecs specs, string sourceHash, string modelSignature)` ; l'énumération `LineStatus` vaut `Usable`, `StaleSource`, `StaleModel`, `NodeMismatch` ou `BadSchema`. Les contrôles se font dans l'ordre : schéma, empreinte, signature, nombre de nœuds.
  - `RacingLine LearnedLine.LineOn(StageSetup stage, in VehicleSpecs specs)` rend `new RacingLine(new DrivableCorridor(stage, Limits.ToCorridorOptions(specs)), LineOffsetsMeters)`.
  - `AiDriver LearnedLine.CreateDriver(StageSetup stage, in VehicleSpecs specs)` rend `new AiDriver(specs, LineOn(…), Capability, Pace, SpeedScale)`.

## 3. Capacité commune (prompt 02)

- **Déplacement.** `DriverCapabilityProbe` passe de `src/RacingGame.Race.Dedicated` à `src/RacingGame.Race.Server`.
  - Il devient `public static class DriverCapabilityProbe` avec `public static DriverCapability Measure(in VehicleSpecs specs)`.
  - `DedicatedServer` l'appelle à son nouvel emplacement, et l'ancien fichier disparaît.
- **Test.** Dans un projet de tests qui référence déjà `Harness` et `Race.Server` (à vérifier dans les `.csproj`, sans autre exploration), `DriverCapabilityProbe.Measure` est comparé à `AiCapabilities.CapabilityOf` sur `porsche_992_gt3_cup`, tableau par tableau.
  - Égalité au bit attendue.
  - Un écart n'est pas bloquant : il est signalé au compte rendu avec les valeurs, et le test garde une tolérance relative de 1e-4 avec un commentaire. Le harnais n'est pas modifié.

## 4. Outil `--ai-lines` (code au prompt 02, exécution au prompt 03)

- **Fichier.** `src/RacingGame.DevTools/AiLinesTool.cs`, sur le modèle de `DeterminismReportTool` (constantes `Flag` et `Usage`, test dans `Program.cs`).
- **Arguments.** `--ai-lines [--content <dossier content>] [--stage <id>] [--vehicle <id>] [--iterations N (30)] [--parallel N (0 = tous les cœurs)]`.
  - Sans `--stage` ni `--vehicle`, l'outil traite tous les couples.
  - Un circuit ouvert (couloir qui n'est pas une boucle) est sauté, avec la raison « spéciale ouverte ».
- **Traitement de chaque couple, dans l'ordre alphabétique (circuit, puis véhicule).**
  1. `capability = DriverCapabilityProbe.Measure(specs)`.
  2. Lancer `OptimalLapSearch.Run` avec ces options :
     - `Method = Learning`, `MaxIterations = N`, `Seed = 0`, `Limits = Curbs`, `MaxParallelism` selon l'argument ;
     - aucun budget en temps : la valeur de `MaxSeconds` qui désactive le plafond, à lire dans `OptimalLapSearch` ;
     - `Run = new LapRunOptions { OpponentModel = true }`.
  3. Si `!result.Valid` : pas de fichier, raison « aucun tour valide ».
  4. Valider, en partant de p = `result.Pace` et en essayant au plus 4 fois :
     - créer `AiDriver(specs, ligne de result, capability, p, result.SpeedScale)` ;
     - lancer `RunStint(warmup = result.WarmupLaps, laps = 5, OpponentModel = true)` ;
     - accepter si `!Lost` et `LimitExcessLaps == 0`, sinon p ← p × 0,99 et recommencer.
     - Après 4 échecs : pas de fichier, raison « validation : <LossReason> au tour k ».
  5. Écrire le `LearnedLine` (`Learned = true`, `Pace = p`, `SearchPace = result.Pace`) dans `content/stages/<circuit>/ai/<véhicule>.line.json`.
- **Sortie.** Une ligne par couple : `circuit véhicule statut tour_recherche tour_validation_min rythme marge itérations secondes_écoulées`, puis un total. Le code de retour vaut 0, même si des couples échouent.
- **Déterminisme.** Mêmes entrées, même fichier, octet pour octet. Un test sur `SyntheticStage.Oval()` avec 3 itérations et 2 tours de validation l'exige : l'outil expose pour cela une méthode `internal` testable qui ne fait pas d'entrée-sortie.

## 5. Résolution et repli (prompt 06)

- **Classe.** `public sealed class AiLineSource` dans `src/RacingGame.Race.Server/AiLineSource.cs`.
  - Constructeur : `(Func<string, string?> contentDiskPath, string cacheDirectory, Action<string>? warn = null)`. `contentDiskPath` rend le chemin disque d'un chemin relatif au contenu (`stages/<s>/ai/<v>.line.json`, `vehicles/<v>/vehicle.json`, `stages/<s>/stage.json`), ou `null`.
  - Méthode : `LearnedLine Resolve(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, VehicleConfiguration configuration, out LineOrigin origin)`. L'énumération `LineOrigin` vaut `Content`, `Cache` ou `Computed`.
  - Une ligne résolue est gardée en mémoire par couple : un second appel rend le même objet.
- **Ordre de résolution.**
  1. Calculer l'empreinte et la signature. Si `vehicle.json` ou `stage.json` n'est pas sur disque, il n'y a pas d'empreinte : passer directement au calcul (étape 4), sans cache.
  2. Fichier de contenu `Usable` : origine `Content`.
  3. Fichier de cache `<cacheDirectory>/<stageId>/<vehicleId>.line.json` `Usable` : origine `Cache`.
  4. Sinon, calculer un repli :
     - capacité `DriverCapabilityProbe.Measure` ;
     - couloir `TrackLimits.Curbs.ToCorridorOptions(specs)` ;
     - décalages = 0,6 × `LineOptimizer.Optimize(corridor, capability).Line.Offsets` ;
     - `SpeedScale` à 1 partout, `Pace = AiLineSource.FallbackPace` (0,9), `Learned = false`, tours à 0, `ValidationLapSeconds` vide.
     - L'écrire dans le cache. Une erreur d'entrée-sortie produit un avertissement, jamais une exception. Origine `Computed`.
  5. À chaque `Computed`, et pour tout fichier de contenu présent mais refusé, appeler `warn` avec ce texte : `IA : pas de ligne apprise à jour pour <v> sur <s> (<LineStatus ou « absente »>) ; ligne de repli, rythme réduit. Régénérer : dotnet run --project src/RacingGame.DevTools -c Release -- --ai-lines --stage <s> --vehicle <v>`.
- **Cache par défaut.** `AiLineSource.DefaultCacheDirectory` vaut `Path.Combine(Environment.GetFolderPath(SpecialFolder.LocalApplicationData), "RacingGame", "ai-lines")`.

## 6. Mesures du prompt 01 (rapport `docs/mesures/ia-rythme-sebring.md`)

À Sebring, en `porsche_992_gt3_cup`, avec la capacité `AiCapabilities.CapabilityOf` :

1. L'IA actuelle (`RacingLine.Constant(…, 0)`, rythme 0,8) : 1 tour d'échauffement et 3 tours lancés, avec le modèle du joueur, puis avec le modèle des adversaires.
2. `OptimalLapSearch.Run`, avec `Method = Learning`, 30 itérations, la valeur de `MaxSeconds` qui désactive le plafond, et `Run.OpponentModel = true` : validité, tour, tour régulier, itérations, durée écoulée et rythme.
3. Le pilote appris (`LineOffsets`, `SpeedScale`, `Pace`) : 1 tour d'échauffement et 10 tours lancés avec le modèle des adversaires, puis avec le modèle du joueur. Noter les tours, les pertes de contrôle et les tours hors limites.
4. Le rythme du pilote appris multiplié par f ∈ {0,90 ; 0,92 ; 0,94 ; 0,96 ; 0,98 ; 1,00} : 1 tour d'échauffement et 2 tours lancés avec le modèle des adversaires. On garde le meilleur tour T(f).
   - Ajuster par moindres carrés r(f) = T(f)/T(1) ≈ 1 + S·(1 − f).
   - Donner S à 3 décimales, avec l'écart maximal de l'ajustement.
5. Le coût du repli : durée de `AiCapabilities.CapabilityOf`, sans cache (appeler `CalibrationEnvelope.MeasureEnvelope`), et de `LineOptimizer.Optimize` sur le couloir `TrackLimits.Curbs`.
6. La pluie : refaire la mesure 3 avec 3 tours lancés, en eau installée comme dans un scénario de pluie existant (grep `TrackWaterState` dans `src/RacingGame.Harness`) et avec un `WetGripField` sur le pilote.
7. Lire `git log -S "sebringDirectory" -- tests/RacingGame.AI.Tests/Ia/TourOptimalScenarios.cs` et rapporter en une ligne pourquoi `VerifyUpToDate` exclut Sebring.
