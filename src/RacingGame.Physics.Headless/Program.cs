using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Harness;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;
using RacingGame.Physics.Headless.Registres;

// Vehicle the calibration scenarios (masses, downforce, ABS/TC, LEDs, cockpit, fuel, Sebring kerb...) are tuned on.
const string ReferenceVehicle = HarnessLoader.ReferenceVehicle;
const string SecondVehicle = "mercedes_amg_gt3";

// UTF-8 so the accented check names survive the redirection of each check process to the launcher (SuiteRunner).
Console.OutputEncoding = Encoding.UTF8;
HeadlessEnvironment.Apply();

// Outils déplacés dans RacingGame.DevTools (plan 125) : le drapeau n'est plus lu ici.
string[] movedFlags = ["--write-session", "--ffb-replay", "--ffb-benchmark", "--road-frames", "--bank-report", "--ai-diagnose", "--lap",
    "--build-rubber-map", "--build-drainage-map", "--replay-info", "--ai-lap", "--export-mltp", "--check-vehicle", "--chassis",
    "--rf2-replay", "--calibrate", "--calibrate-real", "--limit", "--limit-wet", "--offtrack-calibration", "--damage-report", "--calibration-report"];
if (args.FirstOrDefault(argument => movedFlags.Contains(argument, StringComparer.Ordinal)) is { } movedFlag)
{
    Console.Error.WriteLine($"{movedFlag} : outil déplacé dans RacingGame.DevTools (dotnet run --project src/RacingGame.DevTools -c Release -- {movedFlag} …)");
    return 2;
}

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

// Registre des contrôles (SuiteRunner les exécute) ; RG_ONLY, RG_SKIP, RG_LIST, RG_JOBS, RG_ORDER : voir le README.
CheckRegistry registry = new();

string packagesDirectory = options.PackagesDirectory;
string siblingStages = Path.GetFullPath(Path.Combine(packagesDirectory, "..", "stages"));
string stagesDirectory = options.StagesDirectory ?? (Directory.Exists(siblingStages)
    ? siblingStages : Path.Combine(AppContext.BaseDirectory, "stages"));

string VehicleManifest(string id) => HarnessLoader.VehicleManifest(packagesDirectory, id);

StageSetup LoadStage(string id) => HarnessLoader.LoadStage(stagesDirectory, id);
CalibrationQss.LoadStage = () => LoadStage("sebring");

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

// Sebring, circuit des contrôles de la suite principale : chargé au premier contrôle qui le demande, une fois par processus.
Lazy<StageSetup> sebringStage = new(() => LoadStage("sebring"));
StageSetup Sebring() => sebringStage.Value;
// Dépendances partagées des registres de contrôles (Registres/) : aucune logique, cf. SuiteContext.
SuiteContext c = new(Run, Bench, stage => registry.Stage = stage, HarnessLoader.LoadSpecs, HarnessLoader.LoadConfiguration, VehicleManifest,
    LoadStage, Sebring, sebringStage, packagesDirectory, stagesDirectory, porscheConfigPath, ReferenceVehicle, SecondVehicle,
    updateFingerprints, () => registry.Checks);
TracksideChecks.Register(c);

if (options.FfbTracePath is { } ffbTracePath)
{
    using StreamWriter csv = new(new FileStream(ffbTracePath, FileMode.CreateNew));
    FfbPhysicsChecks.Register(c, new FfbPhysicsTrace(csv, options.TraceDecimation));
    return SuiteRunner.Run(new SuiteRunner.Request(registry.Checks, false, workerArguments, "trace FFB", InProcess: true));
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
    return SuiteRunner.RunWorker(check);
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
return SuiteRunner.Run(new SuiteRunner.Request(suite, benchMode, workerArguments, title));

// Enregistrement seul : SuiteRunner exécute chaque contrôle dans son propre processus. Bench : mesure du temps réel ou du coût
// (cadences, retards, µs par pas), hors suite bloquante, lancée par --bench ; son verdict dépend de la machine.
void Run(string name, Action test) => registry.Run(name, test);

void Bench(string name, Action test) => registry.Bench(name, test);
