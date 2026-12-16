using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;
using RacingGame.Physics.Headless.Registres;

// Vehicle the calibration scenarios (masses, downforce, ABS/TC, LEDs, cockpit, fuel, Sebring kerb...) are tuned on.
const string ReferenceVehicle = "2024_porsche_992_gt3_r";
const string SecondVehicle = "mercedes_amg_gt3";

// UTF-8 so the accented check names survive the redirection of each check process to the launcher (SuiteRunner).
Console.OutputEncoding = Encoding.UTF8;
HeadlessEnvironment.Apply();

// --write-session : requête de session des scripts tools/godot (SessionWriter).
if (args.FirstOrDefault() == SessionWriter.Flag)
    return SessionWriter.Run(args[1..]);

// --run-check <libellé> : processus d'un seul contrôle, lancé par SuiteRunner ; --bench : banc de mesure (temps réel, coût).
string? runCheck = null;
int runCheckAt = Array.IndexOf(args, SuiteRunner.RunCheckFlag);
if (runCheckAt >= 0)
{
    if (runCheckAt + 1 >= args.Length) return 2;
    runCheck = args[runCheckAt + 1];
    args = args.Where((_, index) => index != runCheckAt && index != runCheckAt + 1).ToArray();
}
bool benchMode = args.Contains("--bench", StringComparer.Ordinal);
if (benchMode) args = args.Where(argument => argument != "--bench").ToArray();
// Arguments qui reconstruisent le même registre dans chaque processus de contrôle.
string[] workerArguments = args;

if (args.FirstOrDefault() == "--ffb-replay")
    return FfbReplay.Run(args[1..]);

// --rf2-replay : rejoue un tour du journal rFactor 2 avec une voiture du jeu (outil de comparaison du couple au volant).
if (args.Contains("--rf2-replay", StringComparer.Ordinal))
    return Rf2JournalReplay.Run(args);

if (args.FirstOrDefault() == "--directinput-runtime")
{
    try
    {
        DirectInputRuntimeScenarios.VerifySimulatedLifecycle();
        Console.WriteLine("PASS runtime DirectInput : cadence configurée, statut et arrêt du travailleur");
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL runtime DirectInput : {ex.Message}");
        return 1;
    }
}

if (args.Contains("--offtrack-calibration", StringComparer.Ordinal))
{
    int vehiclesIndex = Array.IndexOf(args, "--vehicles");
    string packages = vehiclesIndex >= 0 && vehiclesIndex + 1 < args.Length
        ? args[vehiclesIndex + 1] : Path.Combine("content", "vehicles");
    string manifest = Path.Combine(packages, ReferenceVehicle, "vehicle.json");
    if (!File.Exists(manifest))
    {
        Console.Error.WriteLine($"Véhicule introuvable : {manifest}.");
        return 2;
    }
    SoilScenarios.ReportCalibration(LoadSpecs(manifest));
    OffTrackGripScenarios.ReportCalibration(LoadSpecs(manifest));
    return 0;
}

// --damage-report : outil de calibration des dégâts, retiré des arguments avant l'analyse des options.
bool damageReport = args.Contains("--damage-report", StringComparer.Ordinal);
if (damageReport) args = args.Where(argument => argument != "--damage-report").ToArray();

// --update-fingerprints: rewrites fingerprints/solver-m1.json instead of comparing (changes of behaviour wanted outside the architecture plan only).
bool updateFingerprints = args.Contains("--update-fingerprints");
if (updateFingerprints) args = args.Where(argument => argument != "--update-fingerprints").ToArray();

// --update-characterization: rewrites fingerprints/composants-m1.json (référence du plan 121, enregistrée une seule fois, avant l'extraction).
if (args.Contains("--update-characterization"))
{
    ComponentCharacterizationScenarios.Update = true;
    args = args.Where(argument => argument != "--update-characterization").ToArray();
}

if (!HeadlessOptions.TryParse(args, out HeadlessOptions options))
{
    Console.Error.WriteLine(HeadlessOptions.Usage);
    return 2;
}

if (options.ReplayInfoPath is { } replayInfo)
    return ReplayScenarios.Info(replayInfo);

// Registre des contrôles (SuiteRunner les exécute) ; RG_ONLY, RG_SKIP, RG_LIST, RG_JOBS, RG_ORDER : voir le README.
CheckRegistry registry = new();
// Mode chantier : marqueur commité ; présent, RunTuned rapporte ECART sans échouer.
bool tunedMode = TunedCheck.MarkerPresent(TunedCheck.MarkerPath());

string packagesDirectory = options.PackagesDirectory;
string siblingStages = Path.GetFullPath(Path.Combine(packagesDirectory, "..", "stages"));
string stagesDirectory = options.StagesDirectory ?? (Directory.Exists(siblingStages)
    ? siblingStages : Path.Combine(AppContext.BaseDirectory, "stages"));

string VehicleManifest(string id) => Path.Combine(packagesDirectory, id, "vehicle.json");

if (options.CheckVehicle is { } checkVehicle)
    return VehicleContractScenarios.Check(packagesDirectory, checkVehicle);

if (options.CalibrateVehicle is { } calibrateVehicle)
{
    VehicleSpecs calibrated = LoadSpecs(VehicleManifest(calibrateVehicle));
    CalibrationScenarios.Report(calibrateVehicle, calibrated);
    if (Environment.GetEnvironmentVariable("CAL_BALANCE") == "1")
    {
        CalibrationScenarios.ReportBalance(calibrated);
        return 0;
    }
    if (Environment.GetEnvironmentVariable("CAL_TRAIL") == "1")
    {
        CalibrationScenarios.ReportTrailBrake(calibrated);
        return 0;
    }
    if (calibrated.Abs.HasValue && calibrated.TractionControl.HasValue)
        CalibrationScenarios.VerifyDriverAids(calibrateVehicle, calibrated);
    return 0;
}

CalibrationQss.LoadStage = () => LoadStage("sebring");
if (options.CalibrateRealVehicle is { } calibrateRealVehicle)
{
    if (options.WetnessRefMm is { } wetnessRefMm) CalibrationBenchSetup.WetnessReferenceMeters = wetnessRefMm / 1000f;
    return HandlingBenchScenarios.Report(calibrateRealVehicle, LoadConfiguration(VehicleManifest(calibrateRealVehicle)), options.CalibrateGroup, id => LoadConfiguration(VehicleManifest(id)));
}

if (options.LimitVehicle is { } limitVehicle)
    return options.LimitWetCompound is { } limitWet
        ? LimitBenchScenarios.ReportWet(limitVehicle, limitWet, LoadConfiguration(VehicleManifest(limitVehicle)))
        : LimitBenchScenarios.Report(limitVehicle, LoadConfiguration(VehicleManifest(limitVehicle)));

StageSetup LoadStage(string id)
{
    string directory = Path.Combine(stagesDirectory, id);
    Stream Open(string name) => File.OpenRead(Path.Combine(directory, name));
    return StagePackage.Read(Open).Load(Open);
}

if (options.BuildRubberMap && options.StageId is { } rubberStage)
    return RubberBaselineTool.Build(LoadStage(rubberStage), LoadSpecs(VehicleManifest(ReferenceVehicle)),
        Path.Combine(stagesDirectory, rubberStage, "stage.json"), options.CarLaps, options.Spread, options.Seed);

if (options.BuildDrainageMap && options.StageId is { } drainageStage)
    return DrainageMapTool.Build(LoadStage(drainageStage), Path.Combine(stagesDirectory, drainageStage, "stage.json"));

if (options is { RoadFramesStage: { } framesStage, RoadFramesPath: { } framesPath })
    return RoadFramesTool.Export(LoadStage(framesStage), framesStage, framesPath);

if (options.BankReportStage is { } bankStage)
    return BankReportTool.Report(LoadStage(bankStage), bankStage);

// Spéciale des outils (--ai-lap, --damage-report, --lap, --chassis, --ffb-benchmark) ; la suite charge ses circuits dans ses contrôles.
StageSetup? ToolStage()
{
    try
    {
        return LoadStage(options.StageId ?? "sebring");
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"Impossible de charger la spéciale sous « {stagesDirectory} ». {ex.Message}");
        return null;
    }
}

if (options is { AiLapVehicle: { } aiLapVehicle, RecordPath: { } recordPath, StageId: { } aiLapStage })
{
    if (ToolStage() is not { } importedStage) return 2;
    string vehicleJson = VehicleManifest(aiLapVehicle);
    string stageJson = Path.Combine(stagesDirectory, aiLapStage, "stage.json");
    if (!File.Exists(vehicleJson))
    {
        Console.Error.WriteLine($"Véhicule introuvable : {vehicleJson}.");
        return 2;
    }
    return options.AiMode == "optimal"
        ? ReplayScenarios.RecordOptimalLap(aiLapVehicle, LoadSpecs(vehicleJson), vehicleJson, aiLapStage, importedStage, stageJson, recordPath)
        : ReplayScenarios.RecordAiLap(aiLapVehicle, LoadSpecs(vehicleJson), vehicleJson, aiLapStage, importedStage, stageJson, recordPath);
}

if (options is { AiDiagnose: true, DiagnoseVehicle: { } diagnoseVehicle, StageId: { } diagnoseStage })
{
    if (ToolStage() is not { } diagnosisStage) return 2;
    string diagnoseJson = VehicleManifest(diagnoseVehicle);
    if (!File.Exists(diagnoseJson))
    {
        Console.Error.WriteLine($"Véhicule introuvable : {diagnoseJson}.");
        return 2;
    }
    return OptimalLapDiagnosis.Run(diagnoseVehicle, LoadSpecs(diagnoseJson), diagnoseStage, diagnosisStage);
}

if (options is { ExportMltp: true, DiagnoseVehicle: { } exportVehicle, StageId: { } exportStage })
{
    if (ToolStage() is not { } exportStageSetup) return 2;
    string exportJson = VehicleManifest(exportVehicle);
    if (!File.Exists(exportJson))
    {
        Console.Error.WriteLine($"Véhicule introuvable : {exportJson}.");
        return 2;
    }
    VehicleSpecs exportSpecs = LoadSpecs(exportJson);
    return MltpExport.Run(exportVehicle, in exportSpecs, exportStage, exportStageSetup, options.ExportOut);
}

if (damageReport)
{
    if (ToolStage() is not { } damageStage) return 2;
    foreach (string damageVehicle in new[] { ReferenceVehicle, SecondVehicle })
    {
        Console.WriteLine($"  Dégâts : véhicule {damageVehicle}");
        DamageScenarios.Report(damageStage, options.StageId ?? "sebring", damageVehicle, LoadSpecs(VehicleManifest(damageVehicle)));
    }
    return 0;
}

if (options is { LapVehicle: { } lapVehicle, StageId: not null })
{
    if (ToolStage() is not { } lapStage) return 2;
    LapDriver.Report(lapStage, LoadSpecs(VehicleManifest(lapVehicle)), lapVehicle,
        Path.GetFullPath(Path.Combine("artifacts", "sebring-calibration")));
    return 0;
}

if (options.StageId is { } requestedStage && !File.Exists(Path.Combine(stagesDirectory, requestedStage, "stage.json")))
{
    Console.Error.WriteLine($"Impossible de charger la spéciale « {requestedStage} » sous « {stagesDirectory} ».");
    return 2;
}

if (!Directory.Exists(packagesDirectory))
{
    Console.Error.WriteLine($"Dossier des manifestes introuvable : {packagesDirectory}. Indiquez-le avec --vehicles.");
    return 2;
}

string porscheConfigPath = VehicleManifest(ReferenceVehicle);
if (options.ChassisMode is { } chassisMode)
{
    if (ToolStage() is not { } chassisStage) return 2;
    ChassisContactScenarios.Measure(LoadSpecs(porscheConfigPath), chassisStage, chassisMode);
    return 0;
}
if (options.FfbBenchmarkMode is { } benchmarkMode)
{
    if (ToolStage() is not { } benchmarkStage) return 2;
    VehicleSpecs benchmarkSpecs = LoadSpecs(porscheConfigPath);
    if (benchmarkMode == "cpu") FfbPhysicsBenchmark.Run(benchmarkSpecs, benchmarkStage);
    else FfbRealtimeCadenceBenchmark.Run(benchmarkSpecs, benchmarkStage);
    return 0;
}

// Sebring, circuit des contrôles de la suite principale : chargé au premier contrôle qui le demande, une fois par processus.
Lazy<StageSetup> sebringStage = new(() => LoadStage("sebring"));
StageSetup Sebring() => sebringStage.Value;
// Dépendances partagées des registres de contrôles (Registres/) : aucune logique, cf. SuiteContext.
SuiteContext c = new(Run, RunTuned, Bench, stage => registry.Stage = stage, LoadSpecs, LoadConfiguration, VehicleManifest,
    LoadStage, Sebring, sebringStage, packagesDirectory, stagesDirectory, porscheConfigPath, ReferenceVehicle, SecondVehicle,
    updateFingerprints);
TracksideChecks.Register(c);

if (options.FfbTracePath is { } ffbTracePath)
{
    using StreamWriter csv = new(new FileStream(ffbTracePath, FileMode.CreateNew));
    FfbPhysicsChecks.Register(c, new FfbPhysicsTrace(csv, options.TraceDecimation));
    return SuiteRunner.Run(new SuiteRunner.Request(registry.Checks, false, workerArguments, tunedMode, "trace FFB", InProcess: true));
}
RubberSurfaceChecks.Register(c);
TerrainWildlifeChecks.Register(c);
SlopeSkyChecks.Register(c);
OptionsAndLinkChecks.Register(c);
FrontiereClientChecks.Register(c);
FrontierePresentationChecks.Register(c);
MateriauxNativeChecks.Register(c);
ImpactAudioChecks.Register(c);
AiOptimalReplayChecks.Register(c);
RecordingDamageChecks.Register(c);
AeroChecks.Register(c);
PowertrainChecks.Register(c);
RolloverKerbChecks.Register(c);
TireStateChecks.Register(c);
VisualWiperChecks.Register(c);
RealtimeAdversaireChecks.Register(c);
DrivingSolverChecks.Register(c);
FfbPhysicsChecks.Register(c, null);
ControlsCockpitChecks.Register(c);

// Contrôles propres à chaque circuit livré, dans la même suite (--stage <id> n'exécute que ceux d'un circuit).
string[] stageIds = Directory.Exists(stagesDirectory)
    ? Directory.GetDirectories(stagesDirectory).Where(directory => File.Exists(Path.Combine(directory, "stage.json")))
        .Select(directory => Path.GetFileName(directory)).Order(StringComparer.Ordinal).ToArray()
    : [];
foreach (string stageId in stageIds) CircuitChecks.Register(c, stageId);
registry.Stage = null;

if (runCheck is { } checkName)
{
    Check? check = registry.Checks.FirstOrDefault(candidate => candidate.Name == checkName);
    if (check is null)
    {
        Console.Error.WriteLine($"Contrôle inconnu : {checkName}");
        return 2;
    }
    return SuiteRunner.RunWorker(check, tunedMode);
}

IReadOnlyList<Check> suite = registry.Checks;
string title = benchMode ? "banc headless" : "suite headless";
if (options.StageId is { } onlyStage)
{
    suite = suite.Where(check => check.Stage == onlyStage).ToList();
    title += $" du circuit {onlyStage}";
}
else if (options.AeroOnly)
{
    suite = suite.Where(check => check.Name.StartsWith("aérodynamique", StringComparison.Ordinal)).ToList();
    title += " (aérodynamique)";
}
return SuiteRunner.Run(new SuiteRunner.Request(suite, benchMode, workerArguments, tunedMode, title));

// Enregistrement seul : SuiteRunner exécute chaque contrôle dans son propre processus. Bench : mesure du temps réel ou du coût
// (cadences, retards, µs par pas), hors suite bloquante, lancée par --bench ; son verdict dépend de la machine.
void Run(string name, Action test) => registry.Run(name, test);

// Contrôle de réglage : marqueur de chantier présent, l'exception est un ECART, pas un échec.
void RunTuned(string name, Action test) => registry.RunTuned(name, test);

void Bench(string name, Action test) => registry.Bench(name, test);

// A/B du pilote (plan 108, prompt 06) : RG_PHYSICS_MODEL=<fichier> pose ce bloc physicsModel sur le manifeste de la voiture de référence ;
// sans la variable, les manifestes livrés sont lus tels quels (mode historique). Voir variants/README.md.
VehicleConfiguration LoadConfiguration(string path) => Path.GetFileName(path) == "vehicle.json"
    ? PhysicsModelVariant.Load(path, ReferenceVehicle) ?? VehicleConfigLoader.LoadPackage(path).Physics
    : VehicleConfigLoader.Load(path);

VehicleSpecs LoadSpecs(string path) => LoadConfiguration(path).ToVehicleSpecs();


sealed class FlatTrack(SurfaceType surface, float leftGrip = 1f, float rightGrip = 1f, float waterDepthMeters = 0f) : ITrackQuery
{
    public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
    {
        sample = new TrackSurfaceSample
        {
            HeightMeters = 0f, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Dirt,
            GripScale = point.Y >= 0f ? leftGrip : rightGrip, Surface = surface, WaterDepthMeters = waterDepthMeters
        };
        return true;
    }
}
