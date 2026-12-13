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

// --update-fingerprints: rewrites fingerprints/solver.json instead of comparing (changes of behaviour wanted outside the architecture plan only).
bool updateFingerprints = args.Contains("--update-fingerprints");
if (updateFingerprints) args = args.Where(argument => argument != "--update-fingerprints").ToArray();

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
// Manifeste d'origine de la Porsche (plan 109, prompt 13 : basculée au mode nouveau) : les contrôles du solveur historique (modèle de pneu injecté, traces de gomme, tour IA calé sur lui) le lisent.
string porscheLegacyPath = SolverFingerprintScenarios.HistoricalManifest(Path.GetDirectoryName(porscheConfigPath)!);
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
Run("barrières pneus : contacts et butée", () => TireBarrierScenarios.Contact(LoadSpecs(porscheConfigPath), Sebring()));
Run("barrières pneus : état partagé et reset", () => TireBarrierScenarios.SharedAndReset(LoadSpecs(porscheConfigPath), Sebring()));
Run("barrières pneus : manifeste et repli", () => TireBarrierScenarios.Manifest(Path.Combine(stagesDirectory, "sebring")));
Run("barrières pneus : couverture dernier virage Sebring", () => TireBarrierCoverageScenarios.SebringLastTurn(Path.Combine(stagesDirectory, "sebring")));
Run("barrières pneus : aucun rejet au chargement", () => TireBarrierCoverageScenarios.NoRejectedEntry(stagesDirectory));
Run("choc pneus : ChocPneus", () => ChocPneusScenarios.Run(Path.Combine(stagesDirectory, "sebring"), LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("barrières pneus : TireBarrierCullingFingerprint", () => TireBarrierCullingScenarios.Fingerprint(stagesDirectory, LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("barrières pneus : TireBarrierOptionOff", () => TireBarrierOptionScenarios.Off(Path.Combine(stagesDirectory, "sebring"), LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("barrières pneus : empreinte sans configuration", () => TireBarrierScenarios.UnconfiguredFingerprint(LoadSpecs(porscheConfigPath), Sebring()));
Run("barrières pneus : cycle passif et jonction", TireBarrierScenarios.CycleAndJunction);
Run("barrières pneus : TireBarrierHysteresisCases", TireBarrierHysteresisScenarios.Cases);
Run("barrières pneus : TireBarrierHysteresisPassive", TireBarrierHysteresisScenarios.Passive);
Run("barrières pneus : TireBarrierHysteresisLegacy", TireBarrierHysteresisScenarios.Legacy);
Run("mobiles bord de piste : état commun et impulsions", MobileObjectScenarios.SharedContact);
Run("mobiles bord de piste : sommeil réveil et snapshot", MobileObjectScenarios.SleepWakeAndSnapshot);
Run("mobiles bord de piste : balayage et contact entre objets", MobileObjectScenarios.FastAndObjectContact);
Run("mobiles bord de piste : rupture et réinitialisation", MobileObjectScenarios.BreakingAndReset);
Run("mobiles bord de piste : empreinte sans configuration", () => MobileObjectScenarios.UnconfiguredFingerprint(LoadSpecs(porscheConfigPath), Sebring()));
Run("mobiles bord de piste : manifeste et repli", () => MobileObjectScenarios.Manifest(Path.Combine(stagesDirectory, "sebring")));
Run("mobiles bord de piste : GrilleIdentiqueBoucle", () => MobileObjectScenarios.GrilleIdentiqueBoucle(Path.Combine(stagesDirectory, "sebring"), LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("mobiles bord de piste : PublicationTousCircuits", () => MobileObjectScenarios.PublicationTousCircuits(stagesDirectory, LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("mobiles bord de piste : PublicationTousCircuitsSansPlafond", MobileObjectScenarios.PublicationTousCircuitsSansPlafond);
Run("bord de piste : ConeProjete", () => BordDePisteScenarios.ConeProjete(Path.Combine(stagesDirectory, "sebring")));
Run("bord de piste : PlotPercuteParRoue", () => BordDePisteScenarios.PlotPercuteParRoue(Path.Combine(stagesDirectory, "sebring"), LoadSpecs(VehicleManifest("indycar_2026_road"))));
Run("bord de piste : ReglageAbsentActif", BordDePisteScenarios.ReglageAbsentActif);
Run("bord de piste : PanneauIntactLent", () => BordDePisteScenarios.PanneauIntactLent(Path.Combine(stagesDirectory, "sebring")));
Run("bord de piste : PanneauCasseRapide", () => BordDePisteScenarios.PanneauCasseRapide(Path.Combine(stagesDirectory, "sebring")));
Run("bord de piste : OptionCoupee", () => BordDePisteScenarios.OptionCoupee(Path.Combine(stagesDirectory, "sebring"), LoadConfiguration(VehicleManifest(ReferenceVehicle)), LoadSpecs(porscheConfigPath)));
Run("bord de piste : DebrisCasse", () => BordDePisteScenarios.DebrisCasse(Path.Combine(stagesDirectory, "sebring")));
Run("bord de piste : DebrisAbsentSansObjet", BordDePisteScenarios.DebrisAbsentSansObjet);
Run("bordpiste : table de liaison (rang, parent, famille, clip, liaisons)", TracksideBindingScenarios.Table);
Run("bordpiste : mobiles racines à clé replace résoluble", TracksideBindingScenarios.RootsResolvable);
foreach (int hz in new[] { 1000, 2000 })
    Bench($"barrières pneus : cadence chargée {hz} Hz", () => RealtimeBench.TireBarrierCadence(LoadSpecs(porscheConfigPath), hz));
Run("pilote Sebring : rejeu à 60 et 144 images/s", () => TracksidePilotScenarios.Replay(LoadSpecs(porscheConfigPath), Sebring()));
foreach (int hz in new[] { 1000, 2000 })
foreach (bool loaded in new[] { false, true })
    Bench($"pilote Sebring {hz} Hz {(loaded ? "chargé" : "référence")}",
        () => RealtimeBench.TracksidePilot(LoadSpecs(porscheConfigPath), Sebring(), hz, loaded));

if (Environment.GetEnvironmentVariable("RG_TRACKSIDE_STUDY") is "1" or "reference")
{
    foreach (float speed in new[] { 5f, 35f, 90f })
        Run($"étude bord de piste choc frontal {speed} m/s", () => TracksideStudy.Frontal(LoadSpecs(porscheConfigPath), Sebring(), speed));
    Run("étude bord de piste réveil après repos", () => TracksideStudy.StrikeAgain(LoadSpecs(porscheConfigPath), Sebring()));
    Run("étude bord de piste deux voitures", () => TracksideStudy.TwoCars(LoadSpecs(porscheConfigPath), Sebring()));
    Run("étude bord de piste remise à zéro", () => TracksideStudy.ResetAttempt(LoadSpecs(porscheConfigPath), Sebring()));
    foreach (int hz in new[] { 1000, 2000 })
    {
        Bench($"étude bord de piste coût du choc {hz} Hz", () => TracksideBench.ImpactCost(LoadSpecs(porscheConfigPath), Sebring(), hz));
        foreach (bool prototype in new[] { false, true })
        foreach (int count in new[] { 0, 1, 32 })
            Bench($"étude bord de piste {(prototype ? "prototype" : "référence")} {hz} Hz, {count} plots",
                () => TracksideBench.Benchmark(LoadSpecs(porscheConfigPath), Sebring(), hz, count, prototype));
    }
}

if (options.FfbTracePath is { } ffbTracePath)
{
    using StreamWriter csv = new(new FileStream(ffbTracePath, FileMode.CreateNew));
    RunFfbPhysics(new FfbPhysicsTrace(csv, options.TraceDecimation));
    return SuiteRunner.Run(new SuiteRunner.Request(registry.Checks, false, workerArguments, tunedMode, "trace FFB", InProcess: true));
}
Run("traces de glisse : espacement, interruptions, roulement normal et file SPSC", () => SkidMarkScenarios.Verify(LoadSpecs(porscheLegacyPath)));
Run("traces de glisse mode nouveau : voiture dont la saturation publiée est plafonnée à 1, mêmes règles (appui tenu sans trace, sortie large et roue bloquée marquent)", () => SkidMarkScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("gomme : dépôt et rejeu", RubberDepositScenarios.Verify);
Run("gomme : tour enregistré et rejoué", () => RubberDepositScenarios.ReplayLap(ReferenceVehicle, LoadSpecs(porscheConfigPath)));
Run("gomme : format, interpolation, adhérence et publication", RubberScenarios.Verify);
Run("surfaces : catalogue, bornes et matériaux", () => SurfaceCatalogScenarios.Verify(porscheConfigPath));
Run("débris : retour sur piste et balayage", () => TrackDebrisScenarios.DepositAndSweep(LoadSpecs(porscheConfigPath)));
Run("débris : adhérence en virage", () => TrackDebrisScenarios.Cornering(LoadSpecs(porscheConfigPath)));
Run("débris : format et rejeu", () => TrackDebrisScenarios.FormatAndReplay(LoadSpecs(porscheConfigPath)));
RunTuned("sol meuble : arrêt, enfoncement, échouage et glisse (Porsche 992)", () => SoilScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("sol meuble : texture et chasse du retour de force (Porsche 992)", () => OffTrackFfbScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("surfaces : contamination et bilan de dépôt", OffTrackGripScenarios.Contamination);
// Les contrôles de surfaces et de carrossage mesurent le modèle de pneu, pas la suspension. Le premier prend un virage de 2,1 g demandé,
// très au-delà de la limite, où l'issue (maintien ou tête-à-queue) dépend du moindre réglage de la voiture ; le second règle le carrossage par le modèle de pneu.
// Ils tournent donc sur la Porsche à roue coulissante (LegacyPorsche), la voiture livrée est couverte par les autres contrôles.
Run("surfaces : freinage, virage, vibreurs et pneus sales (Porsche 992 à roue coulissante)", () => OffTrackGripScenarios.VehicleGrip(LegacyPorsche()));
RunTuned("gomme : adhérence en virage établi", () => RubberScenarios.Cornering(LoadSpecs(porscheConfigPath)));
Run("gomme : déterminisme du solveur", () => RubberScenarios.Determinism(LoadSpecs(porscheConfigPath)));
Run("autobloquant à rampes : formule", RampLsdScenarios.Formula);
Run("autobloquant à rampes : manifeste", () => RampLsdScenarios.Manifest(porscheConfigPath));
Run("autobloquant à rampes : virage lent en traction", () => RampLsdScenarios.SlowCornerUnderPower(porscheConfigPath));
foreach (string benchVehicle in new[] { ReferenceVehicle, SecondVehicle, "porsche_992_gt3_cup" })
    Run($"banc réel : {benchVehicle}", () => HandlingBenchScenarios.Verify(LoadConfiguration(VehicleManifest(benchVehicle))));
foreach (string limitId in new[] { ReferenceVehicle, SecondVehicle, "porsche_992_gt3_cup" })
    RunTuned($"banc de limite : {limitId}", () => LimitBenchScenarios.Verify(limitId, LoadConfiguration(VehicleManifest(limitId))));
PowertrainBench.Register(Run, id => LoadConfiguration(VehicleManifest(id)), [ReferenceVehicle, SecondVehicle, "porsche_992_gt3_cup", "indycar_2026_road"]);
Run("banc de limite : déterminisme, pneu synthétique, signes et mesures finies", () => LimitBenchScenarios.Invariants(LoadConfiguration(VehicleManifest(ReferenceVehicle))));
foreach (string noiseVehicle in new[] { ReferenceVehicle, "porsche_992_gt3_cup" })
    Run($"retour de force : ligne droite et arrêt sans vibration de la mécanique de direction (angle à ±1 pas de codeur, {noiseVehicle})", () => LimitBenchScenarios.StraightNoise(LoadConfiguration(VehicleManifest(noiseVehicle))));
foreach (string stickVehicle in new[] { ReferenceVehicle, SecondVehicle, "porsche_992_gt3_cup" })
    Run($"retour de force : volant lâché sans vibration entretenue à l'arrêt et à 100 km/h (base simulée, codeur, retard d'envoi, filtre 0/10/25 Hz, {stickVehicle})", () => FfbStickSlipScenarios.Verify(LoadConfiguration(VehicleManifest(stickVehicle))));
Run("retour de force : volant lâché stable à haute vitesse (0, 100, 150 et 200 km/h, filtre 0/10/25 Hz, indycar_2026_road)", () => FfbStickSlipScenarios.Verify(LoadConfiguration(VehicleManifest("indycar_2026_road")), 0f, 100f, 150f, 200f));
Run("direction IndyCar : rapport réel conforme au manifeste et poids du volant sans assistance", () => IndyCarSteeringScenarios.Verify(LoadConfiguration(VehicleManifest("indycar_2026_road"))));
foreach (string benchVehicle in new[] { ReferenceVehicle, SecondVehicle, "porsche_992_gt3_cup" })
    foreach (string benchGroup in new[] { "dry", "wet", "qss" }.Intersect(CalibrationTargets.GroupsOf(benchVehicle)))
    {
        // Sans ABS (Cup), le freinage mouillé se cherche par bissection : un contrôle par composé.
        (string Suffix, int? WetPart)[] parts = benchVehicle == "porsche_992_gt3_cup" && benchGroup == "wet" ? [(" : slick", 0), (" : pluie", 1)] : [("", null)];
        foreach ((string suffix, int? wetPart) in parts)
            RunTuned($"calibrage réel : {benchVehicle} : {benchGroup}{suffix}", () => CalibrationTargetScenarios.Verify(benchVehicle, LoadConfiguration(VehicleManifest(benchVehicle)), benchGroup, id => LoadConfiguration(VehicleManifest(id)), wetPart));
    }
Run("cibles : fichiers valides, uniques, sourcés", CalibrationTargetScenarios.Invariants);
Run("filtre RG_ONLY : plusieurs fragments, casse ignorée, aucun contrôle retenu = échec", CheckFilterScenarios.Verify);
Run("mode chantier : RunTuned rapporte sans échouer, Run échoue", TunedCheck.Verify);
Run("preuve : mesure d'allocation exacte sous collectes forcées par un autre fil (GC concurrente désactivée)", ProofInvarianceScenarios.AllocationMeasureUnderCollections);
Run("preuve : empreinte d'une sortie indépendante de la culture d'affichage", ProofInvarianceScenarios.FingerprintIgnoresDisplayCulture);
Run("météo : échelle d'intensité, interpolation, préréglages, Random, validation, zéro allocation", WeatherScenarios.Verify);
Run("dents : profil, valeurs de référence, bornes, allocation et coude", KerbTeethScenarios.Verify);
Run("dents : revue (continuité à 22 mm, signe de la pente, cap en travers, cap dégénéré)", KerbTeethReviewScenarios.Verify);
Run("dents : fréquence (pic à 74 Hz, amplitude, charge jamais nulle)", () => KerbTeethSolverScenarios.Frequence(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dents : volant (raie 74 Hz du moment de pivot)", () => KerbTeethSolverScenarios.Volant(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dents : stabilité (volant droit 2 s)", () => KerbTeethSolverScenarios.Stabilite(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dents : sans fichier (état identique au bit)", () => KerbTeethSolverScenarios.SansFichier(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dents : allocation (0 octet par pas)", () => KerbTeethSolverScenarios.Allocation(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dents : sebring (champ chargé, contact et couverture aux milieux de bande)", () => KerbTeethScenarios.Sebring(stagesDirectory));
Run("dents : long beach (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.LongBeach(stagesDirectory));
Run("dents : road atlanta (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.RoadAtlanta(stagesDirectory));
Run("dents : daytona (champ chargé, contact, couverture, pas, hauteur et coude)", () => KerbTeethScenarios.Daytona(stagesDirectory));
Run("dalles : profil (valeurs de référence du contrat)", SlabJointScenarios.Profil);
Run("dalles : lecture (bornes refusées)", SlabJointScenarios.Lecture);
Run("dalles : allocation (0 octet sur 10 000 requêtes)", SlabJointScenarios.Allocation);
Run("dalles : sebring (paquet chargé, chaque joint répond)", () => SlabJointScenarios.Sebring(stagesDirectory));
Run("dalles : charge (raie 6,9 Hz, amplitude, charge jamais nulle)", () => SlabJointSolverScenarios.Charge(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dalles : stabilité (volant droit 3 s)", () => SlabJointSolverScenarios.Stabilite(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dalles : sans fichier (état identique au bit)", () => SlabJointSolverScenarios.SansFichier(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("dalles : allocation du pas (0 octet par pas)", () => SlabJointSolverScenarios.Allocation(LoadSpecs(VehicleManifest(ReferenceVehicle))));
Run("drainage : format RWB1, cuvette synthétique, pentes et repli", DrainageScenarios.Verify);
Run("drainage : carte de Sebring (chargement, cuvettes, dévers)", () => DrainageScenarios.Sebring(Sebring()));
Run("eau sur la piste : bilan de masse, équilibre, cuvette, séchage, trajectoire des roues, états initiaux, déterminisme", TrackWaterScenarios.Verify);
Run("eau sur la piste : température saisonnière (évaporation, chronologie)", SeasonTemperatureScenarios.Verify);
Run("eau sur la piste : zéro allocation de Step et du passage des roues", TrackWaterScenarios.Allocation);
Bench("eau sur la piste : coût de Step et zéro allocation", CostBench.TrackWater);
Run("oiseaux : envol (voiture à 55 m/s, x entre -85 et -65 m, tous en vol après stagger + 0,2 s)", BirdScenarios.Envol);
Run("oiseaux : passages à y = -100 (ni alerte ni envol) et y = -15 (alerte sans envol)", BirdScenarios.Passages);
Run("oiseaux : fuite (1,5 s après l'envol, chaque oiseau au-delà de son point)", BirdScenarios.Fuite);
Run("oiseaux : vent (déplacement moyen selon x plus faible avec 8 m/s de vent)", BirdScenarios.Vent);
Run("oiseaux : retour (Calm avant calmMax + 25 s, points à 0,05 m, avec et sans alternate)", BirdScenarios.Retour);
Run("oiseaux : accoutumance (3 envols de 60 s d'intervalle, h entre 0,3 et 0,6)", BirdScenarios.Accoutumance);
Run("oiseaux : continuité (aucun saut > 0,4 m en 1/120 s, second passage à l'atterrissage compris)", BirdScenarios.Continuite);
Run("oiseaux : déterminisme (bit à bit ; Evaluate et point de vue sans effet)", BirdScenarios.Determinisme);
Run("oiseaux : densité Few et pluie à 90 %", BirdScenarios.DensiteEtPluie);
Run("oiseaux : vol plané (toujours en vol, rayon et altitude)", BirdScenarios.VolPlane);
Run("oiseaux : allocation (20 groupes, 300 oiseaux, 32 voitures : 0 octet par Step + Evaluate)", BirdScenarios.Allocation);
Run("oiseaux : hôte (Sebring publie, Lod selon la distance, 0 allocation par Tick)", OiseauxHoteScenarios.Hote);
Run("oiseaux : désactivés (None : ni file, ni publieur, tampon 0, vue identique au bit)", OiseauxHoteScenarios.Desactives);
Run("oiseaux : circuits (cinq circuits : espèces de la recette, modèles, publication)", OiseauxHoteScenarios.Circuits);
Run("oiseaux : rejeu (30, 60 et 144 Hz : mêmes envols aux mêmes instants)", OiseauxHoteScenarios.Rejeu);
Run("oiseaux : vent (vent de la météo transmis à Step)", OiseauxHoteScenarios.Vent);
Bench("aérodynamique : sillage, coût de ComputeWakes avec 32 voitures (AVERT au-delà de 10 µs par pas)", () => AeroWakeCostBench.ComputeCost(LoadSpecs(porscheConfigPath)));
Bench("hôte : coût par module (séquence de référence, p99 et part du Tick par module ; AVERT au-delà du budget de HostFeatureEntry)", HoteBudgetScenarios.Bench);
Bench("oiseaux : coût par image (1 Step + 1 Evaluate, AVERT au-delà de 0,2 ms)", BirdBench.Cost);
Run("adhérence mouillée : eau continue, freinage, virage, aquaplanage par roue, passage des roues, allocation", () => WetGripScenarios.Verify(LoadSpecs(porscheLegacyPath)));
RunTuned("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Porsche)", () => WetTireScenarios.Verify("Porsche", porscheConfigPath));
RunTuned("pneus pluie : composés par nom, fenêtre de température après 120 s d'appui (Porsche)", () => WetTireScenarios.VerifyThermal("Porsche", porscheConfigPath));
RunTuned("pneus pluie : composés par nom, grip sous I 50 et sur le sec, aquaplanage à 1,5 mm (Mercedes-AMG GT3)", () => WetTireScenarios.Verify("Mercedes-AMG GT3", VehicleManifest(SecondVehicle)));
Run("aquaplanage gradué : λ croît entre 0,5, 1,0 et 2,5 mm d'eau (saturation)", AquaplaningDepthScenarios.Verify);
Run("IA mouillée : Sebring I 50 (slick, pneus pluie), profil sec inchangé, couple au volant sous 2 mm d'eau", () => WetAiScenarios.Verify(Sebring(), porscheConfigPath, ReferenceVehicle));
Run("météo et rejeu : averse x20 enregistrée puis rejouée (solveur et eau), replay sec sans champ, composé inconnu refusé", () => WeatherReplayScenarios.Verify(porscheConfigPath));
Run("dévers : A, sans drapeau, 31° en travers (hauteurs de bande)", () => TireContactSlopeScenarios.CaseA(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("dévers : B, avec drapeau, 31° en travers (patch dans le plan tangent)", () => TireContactSlopeScenarios.CaseB(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("dévers : C1, sans drapeau, 31° en long (hauteurs de bande)", () => TireContactSlopeScenarios.CaseC1(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("dévers : C2, avec drapeau, 31° en long (patch dans le plan tangent)", () => TireContactSlopeScenarios.CaseC2(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("dévers : D, 5° avec et sans drapeau (inchangé)", () => TireContactSlopeScenarios.CaseD(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("dévers : E, marche sur sol plat avec et sans drapeau (inchangé)", () => TireContactSlopeScenarios.CaseE(LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
Run("json : configuration, empreintes des véhicules, des surfaces et des spéciales (identiques avant et après le JSON généré)", () => JsonContextScenarios.Verify(packagesDirectory, stagesDirectory));
Run("frontend : repères moteur (Godot, Unreal, Unity) : positions, directions, rotations, bits Godot et aller-retour", EngineCoordinatesScenarios.Verify);
Run("frontend : caméra (cycle des vues, poursuite, convergence du lissage, FOV, zéro allocation)", CameraRigScenarios.Verify);
Run("replay tv : postes (droite, virage à gauche, droite courte, sol relevé, TryLift)", ReplayTvScenarios.VerifyPosts);
Run("replay tv : poses (hélicoptère, poste Tele et Ground, roue)", ReplayTvScenarios.VerifyPoses);
Run("replay tv : montage (droite à 30 m/s, voiture arrêtée, saut, déterminisme, 0 allocation)", ReplayTvScenarios.VerifyEditing);
Run("replay tv : hôte (droite de 600 m, plans 5, 1, 3, 1)", ReplayTvScenarios.VerifyHost);
Run("mode photo : optique et état", PhotoModeScenarios.Verify);
Run("frontend : météo et gomme (extrêmes sec et pluie maximale, lissage monotone, bande droite de 100 m)", FrontendWeatherScenarios.Verify);
Run("ciel : éphéméride (temps sidéral, soleil, lune, phase, culminations, directions monde)", SkyEphemerisScenarios.Verify);
Run("ciel : horloge du site (heure locale vers UTC, trou et répétition d'heure d'été, site.json)", () => SiteClockScenarios.Verify(stagesDirectory));
Run("ciel : éclairage (disque, transmittance, ciel diffus, décalage d'exposition)", SkyLightScenarios.Verify);
Run("ciel : nuit (lune, phase, étoiles, émissifs, rotation céleste, règle des phares)", NightSkyScenarios.Verify);
Run("température de couleur : le cœur seul convertit K en couleur, contrat et JSON de description (1900, 4000, 5600, 6500 K)", () => ColorTemperatureScenarios.Verify(stagesDirectory));
Run("ciel : climat (température du jour, interpolation mensuelle, préréglage proposé, brume, air chaud)", ClimateScenarios.Verify);
Run("ciel : saisons (feuillage, couleurs d'automne, floraison, décalage en latitude, herbe)", SeasonScenarios.Verify);
Run("ciel : horloge de séance (instant UTC accéléré, changement d'heure, pas de republication, rejeu)", SessionClockScenarios.Verify);
Run("vue du ciel : blocs FrameView.Sky et FrameView.Season (mode Actuel, Road Atlanta à 13 h 30 en juin, saisons de janvier et d'octobre, site absent, zéro allocation)", () => SkyViewScenarios.Verify(stagesDirectory));
Run("frontend : catalogues (véhicules et spéciales via DirectoryContentStore, identifiants et ordre)", FrontendContentScenarios.Verify);
Run("frontend : réglages (aller-retour JSON, fichier absent et JSON corrompu ramenés aux défauts, bornes)", FrontendSettingsScenarios.Verify);
Run("host : frameview (tailles, absence de référence, cas Unreal, ordre des roues, version, zéro allocation)", FrameViewScenarios.Verify);
Run("host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, empreinte au bit contre SessionComposer)", GameHostScenarios.Verify);
Run("host : gamehost, peluche (volumes de contact renvoyés à chaque image : même état qu'après un envoi unique)", FrontiereClientScenarios.VerifyKeychainContactsResent);
Run("architecture : dépendances des projets", ArchitectureScenarios.Verify);
Run("garde-fous : builds négatifs de G1 à G7 et témoins conformes", GardeFousScenarios.Verify);
Run("options : catalogue (ids, groupes, bornes, défauts)", OptionsScenarios.Catalogue);
Run("options : écriture (groupes session, weather, render, simulation)", OptionsScenarios.Ecriture);
Run("options : écriture du profil (groupes car, view, controls, ffb)", OptionsScenarios.EcritureProfil);
Run("options : équivalence magasins (valeur relue par le magasin source)", OptionsScenarios.Equivalence);
Run("options : réglages graphiques (magasin, préréglage, valeur périmée)", OptionsScenarios.ReglagesGraphiques);
Run("options : application en partie (car.abs et ffb.gain sur l'hôte headless)", OptionsScenarios.EnPartie);
Run("options : réglage au volant (FfbTune)", OptionsScenarios.ReglageVolant);
Run("options : dossier utilisateur (variable, dossiers par moteur, CopyMissing)", OptionsScenarios.Dossier);
Run("options : commandes copiées (SeedControls)", OptionsScenarios.Copiees);
Run("options : contenu hors moteur (DirectoryHostContent sur le client)", OptionsScenarios.ContenuHorsMoteur);
Run("options : requête de session (JSON, ApplyTo, version, LoadLast)", OptionsScenarios.Requete);
Run("options : verrou (TryAcquire, IsHeld, OwnsUserData)", OptionsScenarios.Verrou);
Run("options : lecture seule (verrou tiers)", OptionsScenarios.LectureSeule);
Run("options : lancement moteur (substitution des arguments)", OptionsScenarios.LancementMoteur);
Run("options : moteur Unreal (FindUnrealEditor, arguments -session et -link)", OptionsScenarios.MoteurUnreal);
Run("options : réglages du launcher ramenés au dépôt courant", OptionsScenarios.ReglagesLauncher);
Run("options : partie lancée (EngineSession simulée)", OptionsScenarios.PartieLancee);
Run("options : oiseaux (défaut, persistance, trois choix, requête)", OptionsScenarios.Oiseaux);
Run("pause : arbitre (raisons Editing, Replay, User dans tous les ordres)", PauseScenarios.Arbitre);
Run("pause : échap (Running et Paused, Maj+Échap, jamais aux liaisons)", PauseScenarios.Echap);
Run("pause : reprise (décompte de 3 s en conduite, immédiate en rejeu)", PauseScenarios.Reprise);
Run("pause : couple (nul en Paused et Resuming, gain repart de 0, 0 octet par Tick)", PauseScenarios.Couple);
Run("lien : protocole (aller-retour JSON, ligne inconnue ignorée, version 2 refusée)", LinkScenarios.Protocole);
Run("lien : dialogue (hello, welcome, pid et poignées de fenêtre)", LinkScenarios.Dialogue);
Run("lien : options à distance (state, Set distant, id inconnu, réglage au volant)", LinkScenarios.OptionsADistance);
Run("lien : pause (Échap, FfbSettings, resume, couple nul, 0 octet par Tick)", LinkScenarios.Pause);
Run("lien : recommencer et quitter (restart, quit, ended)", LinkScenarios.RecommencerEtQuitter);
Run("lien : rupture (launcher détruit en PausedInLauncher)", LinkScenarios.Rupture);
Run("lien : autonome (sans lien)", LinkScenarios.Autonome);
Run("lien : session liée (EngineSession à démarreur simulé)", LinkScenarios.SessionLiee);
Run("frontière : clavier de l'hôte (62 éléments, profil par défaut, HostOptions sans clavier)", InputFrontierScenarios.ClavierHote);
Run("frontière : rejeu (Espace, PageUp, PageDown, Retour arrière)", InputFrontierScenarios.Rejeu);
Run("frontière : caméra libre (W, Tab, bouton secondaire)", InputFrontierScenarios.CameraLibre);
Run("contrôles : profils (duplication, nom pris, inconnu, lecture seule)", ControlsHostScenarios.Profils);
Run("contrôles : capture (mesure, Échap, périphérique débranché)", ControlsHostScenarios.Capture);
Run("contrôles : conflit (remplacer ou abandonner)", ControlsHostScenarios.Conflit);
Run("contrôles : calibration (volant en 3 points, réglage hors plage)", ControlsHostScenarios.Calibration);
Run("contrôles : équivalence écran (fichier égal à ControlsService.Apply)", ControlsHostScenarios.EquivalenceEcran);
Run("contrôles : suspension (verrou d'un autre moteur)", ControlsHostScenarios.Suspension);
Run("contrôles : test d'effet (sortie simulée, arrêt, mode désactivé)", ControlsHostScenarios.TestEffet);
Run("contrôles : ffb par catalogue (ffb.gain suit le profil actif)", ControlsHostScenarios.FfbParCatalogue);
Run("contrôles : télémétrie FFB (points publiés seulement HUD actif, 0 octet par Tick)", ControlsHostScenarios.TelemetrieFfb);
Run("contrôles : présentation (Transmission, GearDiagnostic, cadences)", ControlsHostScenarios.Presentation);
Run("frontière : refus de rapport (motif publié dans FrameView.GearDiagnostic et HostBuffers)", ControlsHostScenarios.GearRefusal);
Run("frontière : accès directs du client (aucun jeton interdit, comparaison pure)", FrontiereScenarios.VerifyAccess);
Run("frontière : références du client (ProjectReference contre la liste attendue)", FrontiereScenarios.VerifyReferences);
Run("contrat d'hôte : assemblage de données (aucune référence, types de données et interfaces seulement)", ContratHoteScenarios.VerifyAssembly);
Run("contrat d'hôte : références des clients (fermeture des ProjectReference, interdits du csproj)", ContratHoteScenarios.VerifyReferences);
Run("contrat d'hôte : jetons interdits (contrat, client Godot, client factice, adaptateur)", ContratHoteScenarios.VerifyTokens);
Run("contrat d'hôte : interfaces implémentées (une seule implémentation sealed dans l'hôte)", ContratHoteScenarios.VerifyInterfaces);
Run("contrat d'hôte : aucune exception sans plan (ReadElsewhere et NotRead)", ContratHoteScenarios.VerifyNoException);
Run("contrat d'hôte : composition (racine chargée par nom, même identité de type, session ouverte par IHostFactory)", ContratHoteCompositionScenarios.VerifyComposition);
Run("contrat d'hôte : 0 octet par Tick (session de la fabrique, client factice sur le contrat seul)", ContratHoteCompositionScenarios.VerifyZeroAllocation);
Run("contrat d'hôte : adaptateur natif (contrat seul, 60 exports, racine NativeAOT)", ContratHoteScenarios.VerifyNative);
Run("contrat d'hôte : constantes de scène (copies du contrat égales aux valeurs du cœur)", ContratHoteScenarios.VerifyConstants);
Run("murs : grille (altitude au pied des murs : cas du contrat, long_beach égal à l'ancien calcul de Godot, JSON décodé)", WallGroundScenarios.Verify);
Run("frontière : launcher (aucun jeton de projet interdit, Host seule référence)", FrontiereScenarios.VerifyLauncher);
Run("frontière : client image seule (aucun réglage, FMOD ni catalogue)", FrontiereScenarios.VerifyImageOnly);
Run("frontière : surface de l'hôte (réflexion : aucun type de Physics, Session, Frontend dans une signature publique)", FrontiereSurfaceScenarios.Verify);
Run("frontière : champs consommés : écrits par l'hôte (chaque champ feuille de FrameView, sessions factices)", FrontiereClientScenarios.VerifyWritten);
foreach (ClientSource client in ClientRegistry.All)
    Run($"frontière : champs consommés ({client.Name}) (chaque champ feuille de FrameView lu par son chemin depuis le bloc, hors NotRead)", () => FrontiereClientScenarios.VerifyFields(client));
foreach (ClientSource client in ClientRegistry.All)
    Run($"frontière : couverture du contrat ({client.Name}) (chaque export de rg_host.h et chaque option de session utilisés, hors catégories fermées et dérogations)", () => FrontiereCouvertureScenarios.Verify(client));
Run("frontière : client Unreal sans règle (aucun jeton supprimé, aucun fichier de contenu lu par un script, JSON lu par les seuls fichiers admis ; Unreal, tools/unreal, tools/reference_client)", FrontiereUnrealScenarios.VerifyNoRule);
Run("frontière : client Godot sans fichier de contenu (aucun nom de content/ hors liste admise, JSON lu par les seuls fichiers admis ; src/clients/RacingGame.Client.Godot hors jonctions de contenu)", FrontiereGodotScenarios.VerifyNoContentFile);
Run("frontière : aucun client ne cite l'autre (aucune source Unreal ne nomme un fichier ou un type de Godot, aucune source Godot un fichier ou un type d'Unreal ; auto-test sur des citations fictives)", FrontiereDoublonsScenarios.VerifyNoCrossCitation);
Run("frontière : formules en double (aucun littéral numérique caractéristique commun aux deux clients ; auto-test sur l'ancienne loi de phase de la lune)", FrontiereDoublonsScenarios.VerifyDuplicateFormulas);
Run("frontière : table de densité de l'herbe (taille du shader Godot et du matériau Unreal = SceneConstants.GrassDensitySamples)", FrontiereDoublonsScenarios.VerifyGrassTableSize);
Run("frontière : particules (rendus des deux clients alimentés par ParticleSpawns seul ; témoin EjectionVelocity détecté)", FrontiereParticulesScenarios.Verify);
Run("frontière : aucune exception transitoire (aucune valeur de table ne contient « transitoire », aucune table PendingPlan*)", FrontiereVueCommuneScenarios.VerifyNoTransient);
Run("l'hôte calcule : équivalence (valeurs publiées = références du plan 79, session Base+ image 400 et commandes hors image)", FrontiereClientScenarios.VerifyHostComputed);
Run("l'hôte calcule : Godot (aucune source ne cite un membre de IPresentationServices ni un service de menu)", HoteCalculeScenarios.VerifyGodot);
Run("l'hôte calcule : Unreal sans port (pendule, pilote, filet, mesure de pneu, table de signaux, sillage, herbe)", HoteCalculeScenarios.VerifyUnreal);
Run("frontière : constantes de présentation (chaque constante lue par les deux clients, anciens noms absents)", FrontiereConstantesScenarios.Verify);
Run("frontière : champs lus par les deux clients (aucune exception de lecture lue par Unreal hors [hôte] et [contrat])", FrontiereVueCommuneScenarios.VerifyBothClients);
Run("frontière : Godot lit les réglages de vue par la vue (aucun jeton de lecture hors vue dans les sources de Godot)", FrontiereVueCommuneScenarios.VerifyGodotSettings);
Run("défaut de simulation : NaN injecté (boucle temps réel, retour de force nul en moins de 35 ms, Porsche 992)", () => SimulationFaultScenarios.InjectedNan(LoadSpecs(porscheLegacyPath)));
Run("défaut de simulation : publié par l'hôte (un événement SimulationFault, Health.Faulted = 1)", SimulationFaultScenarios.PublishedByHost);
Run("frontière : client factice (ProbeClient : RacingGame.Host seul, 10 s en pluie, collision, reset ; 0 octet par Tick et par lecture)", FrontiereClientScenarios.VerifyDummy);
Run("frontière : adversaires (GameHost avec 3 adversaires : OpponentCount, SessionInfo.Opponents, poses finies, roues, 0 octet par Tick)", FrontiereClientScenarios.VerifyOpponents);
Run("hôte : adversaires IA roulent (GameHost avec 2 adversaires et la capacité de conduite : plus de 30 m depuis la grille en 5 s, 0 octet par Tick)", FrontiereClientScenarios.VerifyAiOpponents);
Run("hôte : vue rejouée identique (session de pluie, deux adversaires, oiseaux, 600 images, changement d'essai à l'image 300 ; empreinte de chaque champ de FrameView égale à testdata/hote-reference.txt hors masque)", HoteReferenceScenarios.Verify);
Run("frontière : écrivain unique (chaque champ de premier niveau de FrameView a un seul écrivain : table statique disjointe, octets modifiés par chaque Publish déclarés, table fictive à deux écrivains refusée)", EcrivainUniqueScenarios.Verify);
Run("fonctionnalités : désactivées (adversaires, eau, saisons, billes, oiseaux, audio, traces, dégâts éteints : aucun module composé, 0 octet par Tick, blocs à default, solveur identique à la session aux modules de présentation allumés)", FonctionnalitesDesactiveesScenarios.Verify);
Run("fonctionnalités complètes (chaque entrée de HostFeatures.All : données, lecture Godot ou dérogation motivée, scénario et ancre de documentation existants ; registre incomplet refusé)", FonctionnalitesRegistreScenarios.Verify);
Run("frontière : équivalence chargement véhicule(VehicleInfo contre VehicleSpecs, zones de dégâts, pose de départ Godot, section visuelle)", FrontiereChargementScenarios.Verify);
Run("frontière : équivalence chargement piste (longueur, points de contrôle, grilles de gomme et d'eau, maillage de superposition, météo programmée, composé)", FrontiereChargementPisteScenarios.Verify);
Run("frontière : équivalence caisse (vitesse angulaire et carrossage des roues, mouvement de caisse, drapeaux, hub, repli sans vitesse mesurée ; 600 images)", () => FrontiereCaisseScenarios.Verify(LoadSpecs(porscheConfigPath)));
RunTuned("frontière : équivalence pneus (six vecteurs, 96 cellules, masque de présence, formes et profils du HUD, émissions cumulées, aéro active ; 600 images)", () => FrontierePneusScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("frontière : équivalence tableau de bord (29 signaux et masque, identifiants jumeaux par réflexion, chrono, entrées ; 600 images)", () => FrontiereTableauScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("frontière : équivalence dégâts et essuie-glaces (poids de zone, becquet et aileron, quatre lames ; 200 images)", FrontiereDegatsScenarios.Verify);
Run("frontière : dégâts lus par tous les clients (bloc Damage, décisions en attente)", FrontiereDegatsClientsScenarios.VerifyRead);
Run("frontière : dégâts des adversaires (non calculés par la session, documentés)", FrontiereDegatsClientsScenarios.VerifyOpponents);
Run("frontière : équivalence configuration et tableau de bord (essuie-glaces, écrans, noms de pages ; Porsche et AMG)", () => FrontiereConfigurationScenarios.Verify(porscheConfigPath, VehicleManifest(SecondVehicle)));
Run("frontière : équivalence gomme et eau (textures publiées contre FoldRubber et FoldWater, taille et format, maillage prêt, Tick sans allocation)", FrontiereGommeScenarios.Verify);
Run("frontière : équivalence météo (aspect lissé, débit, tendance, état de piste en piste et hors piste, composé ; 3 chronologies, 20 s)", FrontiereMeteoScenarios.Verify);
Run("vent : modèle (moyennes, direction, rafales bornées, calme, reproductibilité au bit, 0 allocation)", WindScenarios.VerifyModel);
Run("vent : physique (empreinte sans vent, traînée relative, dérive Storm, adversaire, ActsOnCar, rejeu au bit, clés absentes, 0 allocation)", () => WindScenarios.VerifyPhysics(porscheLegacyPath));
Run("vent : souffle (8 voitures rapides les plus proches lues dans FrameView, compte nul à l'arrêt, ordre, 0 allocation)", WindScenarios.VerifyWake);
Run("vent : publié (axes Godot et Unreal pour 45°, Calm et sans Wind nuls, ActsOnCar faux publié, défilement figé en pause, 0 allocation)", WindScenarios.VerifyPublished);
Run("frontière : meteo publiee(nuages et température de WeatherView, interpolés à t = 50 s ; 0,2 et 20 sans chronologie)", FrontiereMeteoScenarios.VerifyPublished);
Run("frontière : équivalence caméra et rejeu (vues, siège, regard arrière, caméra libre en orbite et en vol, statut du rejeu)", FrontiereCameraScenarios.Verify);
Run("frontière : équivalence entrées (actions, caméra libre, ancrages, pose affichée, vitesse, rejeu, file d'événements, jumelles par réflexion ; 0 octet par appel)", () => FrontiereEntreesScenarios.Verify());
Run("frontière : équivalence réglages et menus (météo, gomme, simulation, importation, réglages du véhicule, conditions de session, jumelles par réflexion)", FrontiereReglagesScenarios.Verify);
Run("frontière : équivalence simulations (corps du pilote, peluche, filet de vitre, eau du pare-brise, voyants ; hachés des bits, 1 200 pas)", FrontiereSimulationsScenarios.Verify);
Run("frontière : rejeu refusé au lancement (erreur rendue par la session, aucun processus démarré)", FrontiereRejeuScenarios.LancementRefuse);
Run("frontière : équivalence rejeu et catalogues (véhicules, spéciales, scène visuelle, repère de Godot, verdicts de rejeu : exact, 2 avertissements, 2 refus, 5 erreurs)", FrontiereRejeuScenarios.Verify);
Run("frontière : équivalence pilote et vue (torse, tête, angles et ViewMotionPercent à 0, 100 et 200 % contre DriverBodyDynamics)", FrontierePariteScenarios.VerifyDriverAndView);
Run("frontière : équivalence abri de pluie (caméra dedans, au bord et dehors d'un passage synthétique)", FrontierePariteScenarios.VerifyShelter);
Run("frontière : équivalence surface (état de surface, disques, film d'eau : repos, 50 m/s, gravier, pluie, bitume mouillé, marche arrière, freinage, rayures, Reset)", FrontierePresentationScenarios.Surface);
Run("frontière : équivalence HUD (textes, essence, volant, pneus et bandes, météo, rejeu)", FrontierePresentationScenarios.Hud);
Run("frontière : équivalence écrans (créneaux de l'écran de bord : temps, écart, prédit, vitesse, rapport, essence)", FrontierePresentationScenarios.Ecrans);
Run("frontière : équivalence météo de présentation (mirage, pluie et vitesse de caméra, nuages, couverture lissée)", FrontierePresentationScenarios.MeteoPresentation);
Run("frontière : équivalence émissions (compteurs en particules, plafonds, reliquat, styles de sol)", FrontierePresentationScenarios.Emissions);
Run("particules : pneus (genres, nombres, enveloppes)", ParticuleScenarios.Pneus);
Run("particules : repères Godot et Unreal", ParticuleScenarios.Reperes);
Run("particules : gerbes (proue et jet, toutes voitures, portée)", ParticuleScenarios.Gerbes);
Run("particules : déterminisme, capacité, reset, sans allocation", ParticuleScenarios.Etat);
Run("particules : apparences (table de l'hôte)", ParticuleScenarios.Apparences);
Run("frontière : équivalence caméras (plan de rejeu, poursuite, cap lissé, embarquée)", FrontierePresentationScenarios.Cameras);
Run("frontière : équivalence scène de piste : matériaux et aspect (familles, look, passages couverts, rubans ; sebring, sebring, daytona)", FrontiereSceneScenarios.VerifyAppearance);
Run("frontière : équivalence scène de piste : placement (hachages, herbe, plantes et bord de piste de Sebring)", FrontiereSceneScenarios.VerifyPlacement);
Run("végétation : aucune couronne ne traverse un mur (long_beach)", () => VegetationMursScenarios.Verify("long_beach"));
Run("frontière : densité de l'herbe (table publiée = loi de référence à 0,01 près, bornes et paliers, JSON de description)", () => GrassDensityScenarios.Verify(stagesDirectory));
Run("frontière : équivalence scène de véhicule(œil du pilote, pivot du volant, nœuds de roue ; chaque voiture)", FrontiereSceneScenarios.VerifyVehicle);
Run("frontière : Godot ne lit pas materials_look.json (jetons hors liste justifiée, chaque propriété de Roles et Values lue par Godot)", FrontiereMateriauxScenarios.VerifyGodotDoesNotRead);
Run("frontière : rôles de la description (listes égales aux anciennes expressions de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)", FrontiereMateriauxScenarios.VerifyRoles);
Run("frontière : valeurs de la description (champs égaux aux valeurs de Godot ; sebring, sebring, road_atlanta, daytona, long_beach)", FrontiereMateriauxScenarios.VerifyValues);
Run("frontière : Unreal ne lit pas materials_look.json (tools/unreal/*.py)", FrontiereMateriauxScenarios.VerifyUnrealReads);
Run("vocabulaire : équivalence (anciennes valeurs retrouvées dans StageLook ; sebring, sebring, road_atlanta, daytona, long_beach)", VocabulaireScenarios.VerifyEquivalence);
Run("vocabulaire : drapeaux au vent (chaque nœud animé est un seul drapeau, 10 m au plus)", VocabulaireScenarios.VerifyFlagSize);
Run("rendu : catalogue par moteur (groupes, render.set.*, render.fx.*, écriture de render-settings.json)", RenduReglagesScenarios.VerifyCatalog);
Run("rendu : réglages traités par les deux clients (case Godot, case Unreal, rg_frame_view.h)", RenduReglagesScenarios.VerifyBothClients);
Run("rendu : performances graphiques masquées par défaut, réglables (render.set.perf_overlay)", RenduReglagesScenarios.VerifyPerfOverlay);
Run("rendu : particules réglées par l'hôte (densité, portée des gerbes, capacité, éclairage, Auto en Haut)", ParticuleScenarios.Reglages);
Run("vocabulaire : tous les clients (chaque valeur traitée par chaque client du registre, vocabulaire importé à jour)", VocabulaireScenarios.VerifyAllClients);
Run("frontière : scène de véhicule : données de model.tscn pour Unreal (dimensions cibles, groupe de volant, transformations des nœuds ; valeurs en dur, chaque voiture)", FrontiereSceneVehiculeScenarios.Verify);
Run("natif : télémétrie FFB (rg_host_copy_ffb_telemetry contre HostBuffers.FfbTelemetry)", NativeHostScenarios.VerifyFfbTelemetry);
Run("natif : particules (rg_host_particle_spawns et rg_host_particle_looks contre HostBuffers)", NativeHostScenarios.VerifyParticles);
Run("natif : champs au sol (kinds 2 et 3 de rg_host_copy_road_texture contre HostBuffers)", NativeHostScenarios.VerifyGroundFields);
Run("natif : télémétrie FFB complète (rg_ffb_sample de 56 octets contre HostFfbPoint)", NativeHostScenarios.VerifyFfbTelemetryComplete);
Run("natif : géométrie des pneus (rg_host_set_tire_points, enabled et rim_radius_meters)", NativeHostScenarios.VerifyTireGeometry);
Run("natif : commandes du client (caméra, rejeu, vérifications et périphériques simulés : 16 exports)", NativeHostScenarios.VerifyClientCommands);
Run("natif : longueur du porte-clés (keychain.length_meters contre SessionInfo.Keychain)", NativeHostScenarios.VerifyKeychainLength);
Run("natif : description du véhicule : pneus déformés et porte-clés (keychain, tireDeformation et marqueur Keychain, chaque voiture)", NativeHostScenarios.VerifyVehicleDescriptionAddons);
Run("natif : composition (NativeHost : Porsche 992 Cup sur Sebring, 240 images, double Dispose, échec de création sans thread résiduel)", NativeHostScenarios.VerifyComposition);
Run("natif : API C (exports par pointeurs de fonctions : cycle, erreurs -1, -2, -3, journal)", NativeHostScenarios.VerifyApi);
Run("natif : touches (62 éléments clavier aux codes Godot 4, profil clavier par défaut)", NativeHostScenarios.VerifyKeys);
Run("natif : informations de session (rg_host_session_info, égalités au bit près)", NativeHostScenarios.VerifySessionInfo);
Run("natif : en-tête à jour (rg_frame_view.h régénéré en mémoire et comparé au fichier versionné)", NativeHostScenarios.VerifyHeader);
Run("client de référence : liaison C (ctypes depuis les en-têtes seuls, tailles et offsets des static_assert, rg_frame_view_size)", ReferenceClientScenarios.VerifyBinding);
Run("client de référence : couverture des vues (chaque feuille de la vue, de la session, du visuel, chaque export et événement classé)", ReferenceClientScenarios.VerifyCoverage);
Run("client de référence : API seule et besoins couverts (parties sec, pluie et rejeu : aucun fichier, symbole ou jeton interdit, exports appelés ou exemptés, aucun besoin absent ni manque)", ReferenceClientScenarios.VerifyPlayed);
Run("natif : empreinte du solveur (Porsche 992 Cup, Sebring, 20 000 pas ; appel direct et export identiques, répétable)", NativeHostScenarios.VerifySolverHash);
Run("natif : requête de session (session_path, dernière partie, identifiants seuls, rg_session_resolve)", NativeHostScenarios.VerifySessionRequest);
Run("natif : dossier et verrou (dossier Unreal, commandes copiées, owns_user_data)", NativeHostScenarios.VerifyUserDataLock);
Run("natif : lien (link_name, hello unreal, pause_state 3, resume)", NativeHostScenarios.VerifyLink);
Run("natif : souris et affichage (rg_host_notify_pointer, qualité, mode)", NativeHostScenarios.VerifyPointerAndDisplay);
Run("natif : repère de route (rg_host_road_frame = RoadFrameAt sur Sebring, arguments invalides refusés)", NativeHostScenarios.VerifyRoadFrame);
Run("natif : état de route (rg_host_road_overlay, textures, traces ; égalités au bit près)", NativeHostScenarios.VerifyRoadState);
Run("natif : visuel du véhicule (rg_host_vehicle_visual = VehicleVisualInfo, chaînes et nombres au bit près)", NativeHostScenarios.VerifyVehicleVisual);
Run("natif : ancrages de caméra (rg_host_set_anchors = HostCommands.SetAnchors, vue intérieure atteinte par un client natif)", NativeHostScenarios.VerifyCameraAnchors);
Run("natif : balais d'essuie-glace (rg_host_set_wiper_geometry avant le départ, blade_count et angle publiés pour chaque voiture, refus)", NativeHostScenarios.VerifyWiperGeometry);
Run("natif : pare-brise (rg_host_set_windscreen, gouttes et film publiés sous la pluie, refus)", NativeHostScenarios.VerifyWindscreen);
Run("natif : description de scène (rg_content_describe_stage et _vehicle : JSON de Sebring et de la Porsche 992 Cup égal aux descriptions du cœur, libération, erreurs, œil et pivot du bloc visuel)", NativeHostScenarios.VerifySceneDescription);
Run("natif : rôles, valeurs et vocabulaire de la description (JSON de rg_content_describe_stage : sebring, sebring, road_atlanta, daytona, long_beach égaux aux listes et valeurs en dur, look égal au cœur, version 1, libération sans fuite)", NativeHostScenarios.VerifyRolesAndValues);
Run("natif : constantes (rg_host.h = énumérations de Host)", NativeHostScenarios.VerifyConstants);
Run("natif : positions physiques (rg_keys.h = HostKeys, codes de balayage de rg_win_keys.h)", NativeHostScenarios.VerifyPhysicalPositions);
Run("natif : rejeu à pas fixe (Porsche 992 Cup, Sebring, 20 s ; deux rejeux à 1/60 s par l'API C avec offline_step, 0 puis 50 ms de temps virtuel entre deux images)", NativeHostScenarios.VerifyFixedStepReplay);
Run("chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, allocations", ChassisImpactScenarios.Verify);
Run("chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocations", WheelImpactScenarios.Verify);
Run("conditionnement audio, surfaces, file d’événements et resets", AudioScenarios.Verify);
Run("réglages audio : défauts, bornes, fichier absent ou invalide, aller-retour", AudioSettingsScenarios.Verify);
Run("audio FMOD : DLL préchargées d’un autre dossier (hôte sous Unreal), une seule copie utilisée", FmodPreloadScenarios.Verify);
Run("audio FMOD Studio : bornes des paramètres, rupteur, rapport unique, glissement, bascule de caméra, manifeste Porsche", () => StudioAudioScenarios.Verify(porscheConfigPath));
Run("audio FMOD Studio : manifeste de la Mercedes-AMG GT3 (banque, vibration d’habitacle, rôles, mappage sur son profil)", () =>
    StudioAudioScenarios.Verify(VehicleManifest(SecondVehicle), "audio/rss_gtm_mercer_v8.bank", shared: false));
RunTuned("composé de pneu par essieu : profils migrés à l’identique, compound arrière propre, valeurs refusées", () => TireCompoundScenarios.Verify(porscheConfigPath));
Run("carrossage du pneu : poussée, optimum de μ(γ), répartition sur 3 bandes, cohérence 400/4 000 Hz, zéro allocation (Porsche 992 à roue coulissante)", () => TireCamberScenarios.Verify(LegacyPorsche()));
Run("cinématique de suspension : double triangle (parallélogramme, angles statiques, Ackermann, braquage induit, centre de roulis, leviers), dérivées, tables, zéro allocation", SuspensionKinematicsScenarios.Verify);
Run("cinématique intégrée : égalité sans bloc, manifeste et refus, guide vertical équivalent au guide coulissant (Porsche 992)", () => SuspensionIntegrationScenarios.Equivalence(LegacyPorsche(), VehicleKinematicsScenarios.LegacyManifest(porscheConfigPath, VehicleKinematicsScenarios.PorscheLegacy)));
Run("cinématique intégrée : centre de roulis, transfert de charge géométrique et anti-plongée au freinage (Porsche 992)", () => SuspensionIntegrationScenarios.RollAndDive(LegacyPorsche()));
Run("cinématique intégrée : conservation de l'énergie, cohérence 400/2 000 Hz, zéro allocation (Porsche 992)", () => SuspensionIntegrationScenarios.EnergyAndRate(LegacyPorsche()));
Run("cinématique intégrée : direction par la crémaillère (pivot équivalent, Ackermann émergent, butée, partition du couple, zéro allocation) (Porsche 992)", () => SteeringRackScenarios.Verify(LegacyPorsche()));
Run("hub de suspension : instantané identique aux grandeurs du solveur (roue coulissante et double triangle), lecture sans effet (Porsche 992)", () => SuspensionHubScenarios.Verify(LegacyPorsche(), LoadSpecs(porscheConfigPath)));
RunTuned("rayon par essieu : hauteur de roue au repos, roue libre à 30 m/s, valeur par défaut et refus (Porsche 992 GT3 R)", () => WheelRadiusScenarios.Verify(porscheConfigPath));
RunTuned("rayon par essieu : frontière (SessionInfo avant 0,3175, vitesse angulaire publiée v/(R−δ) à 20 m/s, repli par essieu)", () => WheelRadiusScenarios.VerifyFrontier(porscheConfigPath));
Run("cinématique des véhicules : points d'ancrage de la Porsche 992 (raideurs à la roue, assiette, période de caisse, roulis, plongée, couple au volant, braquage, contre la voie coulissante)", () =>
    VehicleKinematicsScenarios.Verify("Porsche 992", LoadSpecs(porscheConfigPath), LegacyPorsche(), -.04f, -.035f));
Run("cinématique des véhicules : points d'ancrage de la Mercedes-AMG GT3 (raideurs à la roue, assiette, période de caisse, roulis, plongée, couple au volant, braquage, contre la voie coulissante)", () =>
    VehicleKinematicsScenarios.Verify("Mercedes-AMG GT3", LoadSpecs(VehicleManifest(SecondVehicle)),
        VehicleKinematicsScenarios.Legacy(VehicleManifest(SecondVehicle), VehicleKinematicsScenarios.MercedesLegacy), 0f, 0f));
Run("carcasse du pneu : relaxation longitudinale, ressort-amortisseur latéral, cohérence 400/4 000 Hz, zéro allocation, défaut inchangé (Porsche 992)", () => TireCarcassScenarios.Verify(LoadSpecs(porscheLegacyPath)));
Run("constantes physiques des pneus dans le manifeste : défauts à l’identique, surcharges, valeurs refusées", () => TireConstantsScenarios.Verify(porscheConfigPath));
Run("contrat des véhicules : chaque package se charge, se pose, accélère, freine, tourne, couple FFB borné", () => VehicleContractScenarios.Verify(packagesDirectory));
Run("véhicule IndyCar : charge et cohérence des unités et de la géométrie des roues", () => VehicleContractScenarios.VerifyIndyCarGeometry(packagesDirectory));
Run("véhicule IndyCar : banc des trois montes Firestone", () => VehicleContractScenarios.VerifyIndyCarTires(packagesDirectory));
foreach (string folder in VehicleContractScenarios.PackageFolders(packagesDirectory))
    Run($"Empreinte du solveur au bit près : {Path.GetFileName(folder)}, 400 et 1 000 Hz, dix manœuvres", () => SolverFingerprintScenarios.Verify(folder, updateFingerprints));
foreach (string folder in VehicleContractScenarios.PackageFolders(packagesDirectory).Where(SolverFingerprintScenarios.SwitchedToNewModel))
    Run($"Empreinte du mode nouveau au bit près : {Path.GetFileName(folder)}, 400 et 1 000 Hz, dix manœuvres", () => SolverFingerprintScenarios.VerifyNewModel(folder, updateFingerprints));
PhysiqueModeleScenarios.Register(Run, packagesDirectory, porscheConfigPath, Sebring);
ParcCouverture.Register(Run, packagesDirectory);
ParcIndyCar.Register(Run, RunTuned, packagesDirectory);
ParcAmg.Register(Run, RunTuned, packagesDirectory);
ParcGt3R.Register(Run, RunTuned, packagesDirectory);
ParcCup.Register(Run, RunTuned, packagesDirectory);
ParcGrilleMixte.Register(Run, packagesDirectory, Sebring);
Run("parc : liés pont rigide : masse et inertie d'essieu dans le pas (2×2 analytique, égalité à deux roues, inertie, énergie, zéro allocation)", () => SuspensionIntegrationScenarios.RigidAxle(LegacyPorsche()));
Run("pas léger : identique au bit à Step (dix manœuvres de l'empreinte, 400 et 1 000 Hz)", () => PasLegerScenarios.Verify(LoadSpecs(porscheConfigPath)));
Run("session : pas léger identique au bit (joueur, 5 adversaires, essuie-glaces, 400, 1 000 et 2 000 Hz)", () => PasLegerScenarios.VerifySession(LoadSpecs(porscheConfigPath)));
Run("révision du solveur : écriture refusée sans incrément (empreinte modifiée à révision égale)", SolverFingerprintScenarios.VerifyRevisionWrites);
Run("IA : couloir roulable (boucle, spéciale en ligne, matériaux autorisés)", AiDriverScenarios.VerifyCorridors);
Run("gomme : tour de référence le long d'un mur proche de l'axe", () => RubberBaselineTool.VerifyWallClearance(LoadSpecs(porscheConfigPath)));
RunTuned("IA : profil de vitesse, tours de l’ovale pour chaque véhicule, déterminisme, rythme, ligne décalée, spéciale en ligne", () =>
{
    (string Id, VehicleSpecs Specs)[] vehicles = VehicleContractScenarios.PackageFolders(packagesDirectory)
        .Select(folder => (Id: Path.GetFileName(folder), Specs: LoadSpecs(Path.Combine(folder, "vehicle.json"))))
        .OrderBy(vehicle => vehicle.Id != ReferenceVehicle).ThenBy(vehicle => vehicle.Id, StringComparer.Ordinal).ToArray();
    AiDriverScenarios.VerifyProfile(AiDriverScenarios.CapabilityOf(vehicles[0].Id, vehicles[0].Specs));
    AiDriverScenarios.VerifyLaps(vehicles);
});
Run("IA : continuité du braquage (le volant ne fait pas d’à-coups au passage des nœuds de la ligne)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    AiDriverScenarios.VerifySteeringSmoothness(ReferenceVehicle, in specs);
});
Run("IA : limites de piste (Strict, Curbs, Free, marge d’une demi-largeur de voiture) et coefficients de vitesse du profil", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyLimitsAndScale(ReferenceVehicle, in specs);
});
Run("IA : ligne au chrono (bornes du couloir, pente, boucle refermée, premier nœud d’une spéciale, déterminisme, plafond)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyLineOptimizer(ReferenceVehicle, in specs);
});
Run("IA : chrono optimal sur l’ovale (valide, jamais plus lent que le régulier, plus rapide, échauffement, rejeu exact)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyStage("ovale", SyntheticStage.Oval(), ReferenceVehicle, in specs, minimumGainFraction: .04, loops: 1);
});
Run("IA : chrono optimal sur la spéciale en ligne (valide, jamais plus lent que le régulier, plus rapide, rejeu exact)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyStage("spéciale en ligne", SyntheticStage.Chicane(), ReferenceVehicle, in specs, minimumGainFraction: .02, loops: 0);
});
Run("IA : chrono optimal, mêmes options et même tour (parallèle ou séquentiel, graine), budget et repli sur le tour régulier", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyDeterminismAndBudget(ReferenceVehicle, in specs);
});
Run("IA : chrono optimal en limites strictes (marge d’une demi-largeur de voiture, ligne et trajectoire dans le couloir)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    OptimalLapScenarios.VerifyStrictLimits(ReferenceVehicle, in specs);
});
Run("tour optimal : ancien mode identique (OptimalLapMethod.Learning, temps de l'ovale et de la spéciale en ligne au bit près)", () =>
{
    VehicleSpecs specs = LoadSpecs(porscheLegacyPath);
    TourOptimalScenarios.VerifyLegacyIdentical(ReferenceVehicle, in specs);
});
Run("tour optimal : fichiers à jour (empreinte des .optimal.json hors Sebring)", () => TourOptimalScenarios.VerifyUpToDate(stagesDirectory, packagesDirectory));
Run("optimal : export piste (Sebring : nœuds du couloir Curbs, courbure intégrée 2π à 1 %, left > right)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    MltpExportScenarios.VerifyTrack(Sebring(), "sebring", in specs);
});
Run("optimal : export identification (GT3 R : appui en v², skidpad avec maximum de Fy/Fz par essieu, g-g-v égal à MeasureEnvelope à 2 %)", () =>
{
    VehicleSpecs specs = LoadSpecs(VehicleManifest(ReferenceVehicle));
    MltpExportScenarios.VerifyIdentification(ReferenceVehicle, in specs);
});
Run("Replay : aller-retour d’écriture et de lecture, toutes les commandes au bit près", ReplayScenarios.RoundTrip);
Run("Replay : taille bornée d’un flux de 160 000 pas qui varient à chaque pas", ReplayScenarios.SizeBound);
Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Porsche 992)", () =>
    ReplayScenarios.RecorderIsTransparent(ReferenceVehicle, LoadSpecs(porscheConfigPath)));
Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Porsche 992)", () =>
    ReplayScenarios.DeterministicLap(ReferenceVehicle, LoadSpecs(porscheConfigPath)));
Run("Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Mercedes-AMG GT3)", () =>
    ReplayScenarios.RecorderIsTransparent(SecondVehicle, LoadSpecs(VehicleManifest(SecondVehicle))));
Run("Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Mercedes-AMG GT3)", () =>
    ReplayScenarios.DeterministicLap(SecondVehicle, LoadSpecs(VehicleManifest(SecondVehicle))));
Run("Replay : fichiers tronqués, de signature ou de version fausse, altérés ou aux comptes incohérents refusés", ReplayScenarios.InvalidFiles);
Run("Replay : compatibilité (exact, avertissement, refus)", ReplayScenarios.Compatibility);
Run("enregistrement : tour du joueur rejoué à l'identique", () => RecordingScenarios.ReplayedIdentically(LoadConfiguration(porscheConfigPath), LoadSpecs(porscheConfigPath)));
Run("enregistrement : zéro allocation par pas", RecordingScenarios.ZeroAllocationPerStep);
Run("enregistrement : réserve vide", RecordingScenarios.EmptyReserve);
Run("enregistrement : hôte (essai de plus de 0,5 s écrit sous replays/, rechargé avec un verdict Exact)", RecordingScenarios.HostWritesLap);
RunTuned("Dégâts : section Porsche (valeurs et zones des 12 sphères)", () => DamageScenarios.PorscheSpecs(porscheConfigPath));
Run("Dégâts : zone automatique d'une sphère sans champ", () => DamageScenarios.AutomaticZone(porscheConfigPath));
Run("Dégâts : manifeste sans section (Damage == null)", () => DamageScenarios.NoSection(porscheConfigPath, VehicleManifest(SecondVehicle)));
Run("Dégâts : mode dans le rejeu v3, version 2 refusée, mode transmis au solveur", () =>
    DamageScenarios.ReplayMode(LoadConfiguration(porscheConfigPath), LoadSpecs(porscheConfigPath), Sebring()));
Run("Dégâts : choc frontal à 5, 30, 60 et 100 km/h (écrasement par zone, énergie dissipée bornée)", () => DamageScenarios.FrontalImpacts(LoadSpecs(porscheConfigPath)));
Run("Dégâts : glissade le long d'un mur et choc de coin avant gauche", () => DamageScenarios.SlideAndCorner(LoadSpecs(porscheConfigPath)));
Run("Dégâts : modes Off, VisualOnly et Full (trajectoire au bit près), reset, zéro allocation", () => DamageScenarios.ModesAndAllocation(LoadSpecs(porscheConfigPath)));
Run("Dégâts : roues faussées, direction, rupture et fuite de pneu", () => DamageScenarios.WheelsAndSteering(LoadSpecs(porscheConfigPath)));
RunTuned("Dégâts : calibration Porsche (tour propre de Sebring mesuré sans verdict, à recalibrer ; atterrissage, écrasement frontal à 60 km/h)", () =>
    DamageScenarios.PorscheCalibration(Sebring(), ReferenceVehicle, LoadSpecs(porscheConfigPath)));
RunTuned("Dégâts : calibration Mercedes-AMG GT3 (tour propre de Sebring mesuré sans verdict, à recalibrer ; frontal 60 km/h entre 0,20 et 0,45 m)", () =>
    DamageScenarios.PorscheCalibration(Sebring(), SecondVehicle, LoadSpecs(VehicleManifest(SecondVehicle))));
Run("Dégâts : deux chocs frontaux successifs à 30 km/h (géométrie de collision écrasée, second contact plus tard)", () => DamageScenarios.SuccessiveFrontalImpacts(LoadSpecs(porscheConfigPath)));
Run("Dégâts : aéro, refroidissement et moteur (appui, eau sur 60 s, surrégime, casse, moteur serré, VisualOnly)", () => DamageScenarios.AeroCoolingEngine(LoadSpecs(porscheConfigPath)));
Run("Dégâts : tableau de bord damageWarning, force audio et réglage du mode", () => DamageScenarios.WarningAudioSetting(LoadSpecs(porscheConfigPath)));
Run("synthèse des chocs : déterminisme, niveaux, matières, vue, voix, allocations", ImpactSynthScenarios.Verify);
Run("frottement contre un mur : silence, niveau, hauteur, déterminisme, allocations", ScrapeSynthScenarios.Verify);
Run("branchement des chocs : filtrage par réglage, matière, gain, frottement, Studio muet", ImpactRoutingScenarios.Verify);
Run("échantillons de choc : manifeste, paliers, variantes, fichiers absents", ImpactSampleScenarios.Verify);
Run("champ acoustique : lecture, interpolation, matière, absences", AcousticFieldScenarios.Verify);
Run("réverbération : modèle, lissage, réglages", ReverbScenarios.Verify);
Run("réverbération appliquée : écouteur, vue, interrupteur, tentative", ReverbScenarios.VerifyApplied);
Run("vibrations des roues dans l’habitacle : filtre, file, rééchantillonnage, stéréo, fondu, robustesse, configuration, Porsche", () => CabinVibrationScenarios.Verify(porscheConfigPath, LoadSpecs(porscheConfigPath)));
Run("vibrations des roues dans l’habitacle : configuration et réponse à la bosse de 30 mm (Mercedes-AMG GT3)", () =>
    CabinVibrationScenarios.Verify(VehicleManifest(SecondVehicle), LoadSpecs(VehicleManifest(SecondVehicle)), shared: false, delayToleranceSteps: 2f));
RunAero();
RunPowertrain();
RunTuned("ABS et antipatinage comparés à la même voiture sans aides (Porsche 992)", () =>
    CalibrationScenarios.VerifyDriverAids("Porsche 992 GT3 R", LoadSpecs(porscheConfigPath)));
Run("glisse avant de se retourner : cercle de 35 m à vitesse croissante, inclinaison sous 12° (quatre voitures)", () =>
{
    foreach (string id in new[] { "indycar_2026_road", "mercedes_amg_gt3", "porsche_992_gt3_cup", ReferenceVehicle })
        RolloverScenarios.SlidesBeforeRolling(id, LoadSpecs(VehicleManifest(id)));
});
Run("glisse avant de se retourner : replay du joueur, IndyCar au virage 6 de Long Beach (commandes rejouées, inclinaison sous 12°)", () =>
    RolloverScenarios.PlayerReplay("indycar_2026_road", LoadConfiguration(VehicleManifest("indycar_2026_road")), LoadStage("long_beach"),
        Path.Combine(Path.GetDirectoryName(SolverFingerprintScenarios.ReferenceFile())!, "..", "replays", "indycar-long-beach-virage6-retournement.rgreplay")));
Run("virage à grand rayon avec appui aéro (Porsche 992)", () =>
    DynamicsScenarios.DownforceCornering("Porsche 992 GT3 R", LoadSpecs(porscheConfigPath)));
RunTuned("calibrage Mercedes-AMG GT3 : ABS et antipatinage comparés à la même voiture sans aides", () =>
    CalibrationScenarios.VerifyDriverAids("Mercedes-AMG GT3", LoadSpecs(VehicleManifest(SecondVehicle))));
// Bandes E1, E2, E4 : targets/mercedes_amg_gt3.json (groupe straight).
RunTuned("calibrage Mercedes-AMG GT3 : accélération, freinage 200-0, vitesse atteinte et points de passage des rapports", () =>
    CalibrationScenarios.VerifyPerformance("Mercedes-AMG GT3", LoadSpecs(VehicleManifest(SecondVehicle)),
        CalibrationScenarios.PerformanceBands.From(SecondVehicle)));
Run("virage à grand rayon avec appui aéro (Mercedes-AMG GT3)", () =>
    DynamicsScenarios.DownforceCornering("Mercedes-AMG GT3", LoadSpecs(VehicleManifest("mercedes_amg_gt3"))));
Run("sondes de caisse au repos : aucune au contact (Porsche 992 et Mercedes-AMG GT3)", () =>
{
    DynamicsScenarios.RestingChassisClearance("Porsche 992 GT3 R", LoadSpecs(porscheConfigPath));
    DynamicsScenarios.RestingChassisClearance("Mercedes-AMG GT3", LoadSpecs(VehicleManifest("mercedes_amg_gt3")));
});
Run("vibreurs : Porsche sur le premier vibreur en ligne droite de Sebring", () =>
{
    StageSetup sebring = Sebring();
    VehicleSpecs baseline = LoadSpecs(porscheConfigPath);
    foreach (float damping in new[] { 1f, .6f, 1.6f })
        foreach (float spring in new[] { 1f, .75f })
        {
            VehicleSpecs v = baseline;
            v.FrontSuspension = baseline.GetSuspension(true) with { DampingNsPerMeter = baseline.GetSuspension(true).DampingNsPerMeter * damping, SpringRateNPerMeter = baseline.GetSuspension(true).SpringRateNPerMeter * spring };
            v.RearSuspension = baseline.GetSuspension(false) with { DampingNsPerMeter = baseline.GetSuspension(false).DampingNsPerMeter * damping, SpringRateNPerMeter = baseline.GetSuspension(false).SpringRateNPerMeter * spring };
            Console.WriteLine($"  -- amortisseur ×{damping}, ressorts ×{spring}");
            KerbScenarios.KerbCrossing(v, sebring.Terrain, sebring.Course.Road, .15f);
        }
});
Run("bosses : balayage de mesure (Porsche 992)", () =>
{
    VehicleSpecs baseline = LoadSpecs(porscheConfigPath);
    Console.WriteLine($"  débattement {baseline.GetSuspension(true).TravelMeters * 1000f:F0} mm, avant {baseline.GetSuspension(true).EstimateStaticCompressionMeters(baseline.MassKg * 9.80665f * .22f) * 1000f:F0} mm statique");
    BumpScenarios.Sweep("base", baseline);
    VehicleSpecs stop = baseline;
    stop.FrontSuspension = baseline.GetSuspension(true) with { HydraulicDampers = new(6500, 6500, 6500, .65f, 25000f, 2f) };
    stop.RearSuspension = baseline.GetSuspension(false) with { HydraulicDampers = new(6500, 6500, 6500, .65f, 25000f, 2f) };
    BumpScenarios.Sweep("butée", stop);
    VehicleSpecs soft = baseline;
    soft.FrontSuspension = baseline.GetSuspension(true) with { HydraulicDampers = new(6500, 3500, 8000, .65f, 25000f, 2f) };
    soft.RearSuspension = baseline.GetSuspension(false) with { HydraulicDampers = new(6500, 3500, 8000, .65f, 25000f, 2f) };
    BumpScenarios.Sweep("blow-off+butée", soft);
});
Run("échauffement de la bande au freinage et en virage (Porsche 992)", () =>
{
    TireThermalScenarios.BrakingHeat(LoadSpecs(porscheConfigPath));
    TireThermalScenarios.CorneringHeat(LoadSpecs(porscheConfigPath));
});
Run("thermique pneu : hystérésis (cas de référence 2787,5 W)", TireThermalModelScenarios.Hysteresis);
Run("thermique pneu : pas à trois nœuds (cas de référence du contrat)", TireThermalModelScenarios.ThreeNodeStep);
Run("thermique pneu : couvertures (départ à 80 °C, pression 1,893928 bar)", TireThermalModelScenarios.Blankets);
Run("thermique pneu : sans bloc identique (l'ancien chemin ignore l'hystérésis)", TireThermalModelScenarios.NoBlockIdentical);
Run("thermique pneu : chauffe sur Sebring (départ à froid, 3 tours d'échauffement)", () =>
    TireWarmupScenarios.Sebring(Sebring(), LoadSpecs(VehicleManifest(ReferenceVehicle)), ReferenceVehicle));
Run("thermique pneu : couvertures en session (80 °C au départ, 25 °C sans)", () =>
    TireWarmupScenarios.BlanketsInSession(VehicleManifest(ReferenceVehicle)));
Run("courbes du modèle de pneu à brosses : Fy, Mz, glissement combiné (Porsche 992)", () =>
    TireBrushScenarios.Curves(LoadSpecs(porscheConfigPath)));
Run("angle de saturation selon la charge (Porsche 992)", () =>
    TireBrushScenarios.LoadDependentSaturation(LoadSpecs(porscheLegacyPath)));
Run("frontière du modèle de pneu : adaptateur à brosses à l’identique, modèle injecté pris en compte (Porsche 992)", () =>
    TireForceModelScenarios.Seam(LoadSpecs(porscheLegacyPath)));
Run("température, pression, usure spatiale et allocations du modèle de pneu", DynamicsScenarios.SpatialTireState);
RunTuned("émissions : roulage sec, blocage et ABS (Porsche 992)", () => TireEmissionScenarios.Tarmac(LoadSpecs(porscheConfigPath)));
Run("émissions : burnout à l’arrêt (Porsche 992)", () => TireEmissionScenarios.Burnout(LoadSpecs(porscheConfigPath)));
Run("émissions : mouillé, vapeur et gerbe (Porsche 992)", () => TireEmissionScenarios.Wet(LoadSpecs(porscheConfigPath)));
Run("émissions : patinage mouillé, vapeur (Porsche 992)", () => TireEmissionScenarios.WetSpin(LoadSpecs(porscheConfigPath)));
Run("émissions : gravier et terre (Porsche 992)", () => TireEmissionScenarios.Soils(LoadSpecs(porscheConfigPath)));
Run("émissions : roue en l’air, reset, déterminisme et zéro allocation (Porsche 992)", () => TireEmissionScenarios.State(LoadSpecs(porscheConfigPath)));
Run("émissions : publication des compteurs (Porsche 992)", () => TireEmissionScenarios.Publication(LoadSpecs(porscheConfigPath)));
foreach (string costVehicle in new[] { ReferenceVehicle, "porsche_992_gt3_cup", SecondVehicle, "indycar_2026_road" })
    foreach (int costHz in new[] { 1000, 2000 })
        Bench($"coût du pas par voiture : moyenne et 99e centile, {costVehicle}, {costHz} Hz", () => CostBench.StepCostPerCar(LoadSpecs(VehicleManifest(costVehicle)), costHz));
Bench("émissions : coût à 4 000 Hz (Porsche 992)", () => CostBench.Emissions(LoadSpecs(porscheConfigPath)));
Run("gerbe : répartition", SprayPlumeScenarios.Split);
Run("gerbe : bouffées et concentration", SprayPlumeScenarios.PuffsAndConcentration);
Run("gerbe : pare-brise", SprayPlumeScenarios.Windscreen);
Run("gerbe : déterminisme et zéro allocation", SprayPlumeScenarios.DeterminismAndAllocation);
Run("gerbe : publication des adversaires", () => SprayPlumeScenarios.Publication(LoadSpecs(porscheConfigPath)));

Run("plats de pneu : état, formation, absence de motif au roulement, lecture et validation", TireFlatSpotScenarios.State);
RunTuned("plats de pneu : formation au blocage (Porsche 992)", () => TireFlatSpotScenarios.Lockup(LoadSpecs(porscheConfigPath)));
RunTuned("plats de pneu : valeurs livrées de la Porsche (blocage de 0,5 s et de 1,5 s)", () => TireFlatSpotScenarios.LockupShipped(LoadSpecs(porscheConfigPath)));
Run("plats de pneu : zéro allocation par pas à 4 000 Hz (Porsche 992)", () => TireFlatSpotScenarios.StepAllocation(LoadSpecs(porscheConfigPath)));
Bench("plats de pneu : coût par pas à 4 000 Hz (Porsche 992)", () => CostBench.FlatSpot(LoadSpecs(porscheConfigPath)));
Run("plats de pneu : charge au roulement (Porsche 992)", () => TireFlatSpotScenarios.RollingLoad(LoadSpecs(porscheConfigPath)));
Run("plats de pneu : ressenti au volant et dans l’habitacle (Porsche 992)", () => TireFlatSpotScenarios.SteeringCue(LoadSpecs(porscheConfigPath)));
Run("interpolation entre publications espacées", PresentationScenarios.SpacedPublications);
Run("rejeu en pause : l'horloge de présentation et la rotation des roues s'arrêtent", PresentationScenarios.PausedClockStopsAdvancing);
Run("mouvement de caisse : repos, accélération et validité", VehicleBodyMotionScenarios.RestAndAcceleration);
Run("transmission et interpolation de la déflexion des pneus", PresentationScenarios.TireDeflectionPresentation);
Run("transmission du plat de pneu à la présentation", PresentationScenarios.TireFlatSpotPresentation);
Run("émissions : transmission à la présentation sans interpolation", PresentationScenarios.TireEmissionPresentation);
Run("émissions : conversion des compteurs en particules (reste, plafond, remise de référence)", PresentationScenarios.EmissionParticleBudget);
Run("transmission et interpolation des déformations de pneus (contrat)", TireDeformationScenarios.ContractInterpolation);
Run("déformations de pneus : estimateur à brosses pur", TireDeformationScenarios.BrushEstimator);
Run("déformations de pneus : publication du solveur (Porsche 992)", () => TireDeformationScenarios.SolverPublishes(LoadSpecs(porscheConfigPath)));
Run("déformations de pneus : moteur visuel seul (géométrie, invariants, continuité, gains, bornes, lissage)", TireDeformationScenarios.Visualizer);
Run("déformations de pneus : visual.tireDeformation du vehicle.json (bloc complet, absent, clé inconnue, bornes)", () =>
    TireDeformationScenarios.Configuration(VehicleManifest(ReferenceVehicle)));
Run("déformations de pneus : contours du HUD (même Displace que le pneu 3D, magnification, bornes)", TireDeformationScenarios.HudProfile);
Run("réinitialisation de l’interpolation au changement d’essai", PresentationScenarios.AttemptChange);
Run("mouvements de la tête du pilote : repos, freinage, virage, choc, bornes", () =>
{
    DriverBodyScenarios.RestAndDirections();
    DriverBodyScenarios.BumpLimitAndSafety();
});
Run("filet de vitre : repos, virage, oscillation, ondulation, bornes", DriverBodyScenarios.WindowNetSway);
Run("mouvement caméra : calcul (repos, directions, choc, intensité, cadence, zéro allocation)", CameraMotionScenarios.Verify);
Run("mouvement caméra : hôte (décalage de pose par vue, intensité 0 au bit, habitacle stable sur terrain plat)", CameraMotionScenarios.VerifyHost);
Run("peluche capybara : repos, virage, freinage, oscillation, fil détendu, vrille, contacts, reproductibilité", () =>
{
    KeychainScenarios.RestAndDirections();
    KeychainScenarios.OscillationAndDamping();
    KeychainScenarios.SlackAndTightening();
    KeychainScenarios.TwistAndBounds();
    KeychainScenarios.ContactsAndDeterminism();
});
Run("déformations de pneus : visual.tireDeformation du vehicle.json (Mercedes-AMG GT3)", () =>
    TireDeformationScenarios.Configuration(VehicleManifest(SecondVehicle)));
Run("rétroviseur central : visual.centerMirrorMode (défaut mirror, camera lu, valeur invalide rejetée, Porsche = mirror)", () =>
    VehicleContractScenarios.CenterMirrorMode(VehicleManifest(ReferenceVehicle)));
Run("habitacle sombre : visual.cabinLighting (Porsche lue, absente = pas de sonde, défauts, valeurs invalides rejetées)", () =>
    VehicleContractScenarios.CabinLighting(VehicleManifest(ReferenceVehicle)));
Run("contrat manifeste : visual.hoodCamera (bloc complet du contrat lu, défauts partiels, sans mount, bornes refusées dont mount.pitchHz 200)", () =>
    VehicleContractScenarios.HoodCamera(VehicleManifest(ReferenceVehicle)));
Run("peluche capybara : visual.keychain du vehicle.json (Porsche, absente, désactivée, surcharges invalides)", () =>
    KeychainScenarios.Configuration(VehicleManifest(ReferenceVehicle)));
Run("rétroviseur central : visual.centerMirrorMode (Mercedes-AMG GT3 = mirror)", () =>
    VehicleContractScenarios.CenterMirrorMode(VehicleManifest(SecondVehicle)));
Run("habitacle sombre : visual.cabinLighting (Mercedes-AMG GT3)", () =>
    VehicleContractScenarios.CabinLighting(VehicleManifest(SecondVehicle)));
Run("support de caméra capot : réponse, signes, bras de levier, moyenne d'image, robustesse", HoodMountScenarios.Verify);
Run("peluche capybara : visual.keychain et visual.nodes du vehicle.json (Mercedes-AMG GT3)", () =>
    KeychainScenarios.Configuration(VehicleManifest(SecondVehicle)));
Run("essuie-glace : repos, contact permanent sur la vitre, vent de travers, accélérations", () =>
{
    WiperScenarios.ParkedAndStationary();
    WiperScenarios.StaysOnGlass();
    WiperScenarios.CrosswindAndLateralForce();
    WiperScenarios.BumpAndDeterminism();
});
Run("essuie-glaces : moteur, tringlerie, parking, intermittent, balayage, deux balais, Off = passif", WiperSystemScenarios.MotorAndLinkage);
Run("essuie-glaces : frottement (repos, vitesse, adhérence-glissement, décollage, indépendance, sans allocation)", WiperSystemScenarios.Friction);
Run("essuie-glaces : données du moteur (rotor, courant, événements)", WiperSystemScenarios.MotorData);
Run("pare-brise mouillé : couverture, essuyage, décrochage par le vent, frottement des balais sur vitre mouillée, séchage", WindscreenScenarios.Verify);
Run("pare-brise : glissement des gouttes (vitesse, vent, mouvements de la caisse)", WindscreenScenarios.VerifyDrops);
Run("gerbe : pare-brise reçu", WindscreenDropScenarios.SprayReceived);
Run("pare-brise : eau poussée par les balais (charge, dépôt, traces, remplissage)", WindscreenScenarios.VerifyBlades);
Run("pare-brise simulé : impacts", WindscreenDropScenarios.Impacts);
Run("pare-brise simulé : adhérence et gravité", WindscreenDropScenarios.AdhesionAndGravity);
Run("pare-brise simulé : traînée et écoulement", WindscreenDropScenarios.DragAndFlow);
Run("pare-brise simulé : inertie et vibrations", WindscreenDropScenarios.InertiaAndVibrations);
Run("pare-brise simulé : coalescence", WindscreenDropScenarios.Coalescence);
Run("pare-brise simulé : budget", WindscreenDropScenarios.Budget);
Bench("pare-brise simulé : budget : durée", CostBench.Windscreen);
Run("pare-brise simulé : film et sillages", WindscreenDropScenarios.FilmAndTrails);
Run("pare-brise simulé : balai", WindscreenDropScenarios.Blade);
Run("essuie-glaces : session physique (mode de la commande, balais publiés, file audio, 400 et 2000 Hz, replay)", WiperSystemScenarios.Session);
Run("essuie-glaces : son (silence, porte, tentative, borne, déterminisme, extérieur, sifflement, frottement, clac, allocation, audio.wipers, runtime)", () =>
    WiperAudioScenarios.Verify(VehicleManifest(ReferenceVehicle)));
Run("pluie : son (silence au sec, niveau croissant, toit, déterminisme, gerbe des pneus, crissement mouillé, balais sans broutement, runtime, allocation)", RainAudioScenarios.Verify);
Run("crissement des pneus : silence en appui tenu, crissement en sortie large, composés, mappage, bloc squeal refusé (Porsche 992 GT3 R)", () =>
    TireSquealScenarios.Verify(VehicleManifest(ReferenceVehicle)));
Run("crissement des pneus : silence en appui tenu, crissement en sortie large, composés (Mercedes-AMG GT3)", () =>
    TireSquealScenarios.Verify(VehicleManifest(SecondVehicle), shared: false));
Run("essuie-glaces : audio.wipers du vehicle.json (Mercedes-AMG GT3, absente = silence, valeurs physiques exclues)", () =>
    WiperAudioScenarios.Verify(VehicleManifest(SecondVehicle), shared: false));
Run("essuie-glaces : visual.wipers du vehicle.json (Porsche, absente, 0 et 5 balais, champs inconnus, ancienne forme)", () =>
    WiperSystemScenarios.Manifest(VehicleManifest(ReferenceVehicle), WiperSystemScenarios.PorscheBlades));
Run("essuie-glaces : visual.wipers du vehicle.json (Mercedes-AMG GT3 : deux balais, pivots WiperPivot et WiperPivot2)", () =>
    WiperSystemScenarios.Manifest(VehicleManifest(SecondVehicle), WiperSystemScenarios.AmgBlades));
Run("filtrage du reset et arrêt du thread temps réel", RealtimeLoopScenarios.ResetAndStop);
Run("pause du chrono et reprise du couple au pas suivant", RealtimeLoopScenarios.PauseAndResume);
Run("Rattrapage borné après un retard à 400 Hz", RealtimeLoopScenarios.CatchUpAfterLongStall);
Run("Cadence physique à 400 Hz : fenêtre stable entre deux lectures", RealtimeLoopScenarios.MetricsReadsKeepCompletedWindow);
Run("Fréquence physique 2 000 Hz : lots de 2 pas, cadencement en temps virtuel, replays 2 000 et 400 Hz (Porsche 992)", () => RealtimeLoopScenarios.Physics2000Hz(LoadSpecs(porscheConfigPath)));
Bench("Fréquence physique 2 000 Hz temps réel : 1 990 à 2 010 pas/s, aucun lot abandonné (Porsche 992)", () => RealtimeBench.Physics2000HzRealtime(LoadSpecs(porscheConfigPath)));
Run("fréquences configurées 400/800/1000/2000 Hz, temps, reset et pause", RealtimeLoopScenarios.ConfiguredRates);
Run("Fréquence FFB : ForceFeedbackRate, défaut, liste, rejets, fréquence effective et FollowsBatches", FfbRateScenarios.Rate);
Run("Fréquence FFB : décimation à 360 Hz depuis 400 et 2 000 Hz (lots, moyenne, composante à 19 Hz)", FfbRateScenarios.Decimation);
Run("Fréquence FFB : débordement de la file, 36 lots sautés puis reprise", FfbRateScenarios.Overflow);
Run("Fréquence FFB : un lot par lecture, télémétrie identique au bit près", FfbRateScenarios.SingleBatchMatchesLatest);
Run("échelle de temps de la boucle : cadence proportionnelle, états identiques au pas près (Porsche 992)", () => RealtimeLoopScenarios.TimeScaleKeepsStepsAndResults(LoadSpecs(porscheConfigPath)));
Run("franchissements chronométrés et reset de la spéciale", () => new StageScenarios(Sebring().Course).CrossingsAndReset());
Run("corridor et ordre des points de passage", () => new StageScenarios(Sebring().Course).CorridorAndCheckpointOrder());
Run("instantané : écriture et lecture (StateWriter, StateReader, mode mesure, comparaison profonde)", SnapshotScenarios.WriterAndReader);
Run("instantané : aller-retour au bit (Porsche 992, choc frontal, 1 000 pas après chargement)", () => SnapshotScenarios.RoundTrip(LoadSpecs(porscheConfigPath)));
Run("instantané : tous les champs (comparaison profonde du solveur chargé)", () => SnapshotScenarios.AllFields(LoadSpecs(porscheConfigPath)));
Run("instantané : piste et chrono (eau, gomme, StageTiming)", SnapshotScenarios.TrackAndTiming);
Run("instantané : zéro allocation (1 000 couples SaveState/LoadState)", () => SnapshotScenarios.NoAllocation(LoadSpecs(porscheConfigPath)));
Run("instantané : session avec deux adversaires (aller-retour au bit, taille)", () => AdversairesScenarios.Snapshot(LoadSpecs(porscheConfigPath)));
Run("trafic : cadence 20 Hz à 400, 800, 1 000 et 2 000 Hz", () => WildlifeTrafficScenarios.Cadence(LoadSpecs(porscheConfigPath)));
Run("trafic : contenu (joueur puis adversaires), nouvel essai et file pleine comptée", () => WildlifeTrafficScenarios.ContentAndRetry(LoadSpecs(porscheConfigPath)));
Run("trafic : non configuré null, empreinte identique au bit et 0 octet par pas", () => WildlifeTrafficScenarios.Untouched(LoadSpecs(porscheConfigPath)));
Run("adversaires : solo identique (0 adversaire, liste vide, empreinte et état de la session)", () => AdversairesScenarios.SoloIdentical(LoadConfiguration(porscheConfigPath), LoadSpecs(porscheConfigPath), Sebring()));
Run("adversaires : voitures indépendantes (2 voitures à 200 m, empreinte de chacune égale à la voiture seule)", () => AdversairesScenarios.Independent(LoadSpecs(porscheLegacyPath)));
Run("adversaires : l'eau n'est avancée que par le solveur du joueur (AdvancesTrackState)", () => AdversairesScenarios.WaterAdvancedByPlayerOnly(LoadSpecs(porscheConfigPath)));
Run("adversaires : coût par voiture (0, 1, 5 et 15 adversaires, µs par pas, sans seuil)", () => AdversairesScenarios.Cost(LoadSpecs(porscheConfigPath)));
Run("adversaires : charge à 31 adversaires (1 000 et 2 000 Hz, % du budget, sans seuil)", () => AdversairesScenarios.Load(LoadSpecs(porscheConfigPath)));
foreach ((string layout, string wording) in new[] { ("réparti", "réparti"), ("peloton", "en peloton") })
    Run($"adversaires : charge sur circuit (31 adversaires, gomme et eau, 2 000 Hz, {wording}, sans seuil)", () => AdversairesScenarios.CircuitLoad(LoadConfiguration(porscheConfigPath), ReferenceVehicle, LoadSpecs(porscheConfigPath), Sebring(), layout));
Run("adversaires : feu stop (frein 0,5 allume, frein 0 éteint, après 10 pas)", () => AdversairesScenarios.BrakeLight(LoadSpecs(porscheConfigPath)));
Run("grappes : règle de fusion (six cas numériques)", ParallelismeScenarios.ClusterRule);
Run("gomme et eau : portée d'accès (aucune cellule modifiée au-delà de AccessReachMeters)", ParallelismeScenarios.AccessReach);
Run("adversaires parallèles : identiques au bit à la série (30 adversaires IA, circuit, gomme et eau sous pluie, 2 000 Hz, 3 s)", () => ParallelismeScenarios.BitIdentical(LoadConfiguration(porscheConfigPath), ReferenceVehicle, LoadSpecs(porscheConfigPath), Sebring()));
Run("adversaires parallèles : identiques au bit à la série (31 adversaires IA dont un hors route, série forcée, mêmes conditions)", () => ParallelismeScenarios.BitIdenticalOffRoad(LoadConfiguration(porscheConfigPath), ReferenceVehicle, LoadSpecs(porscheConfigPath), Sebring()));
Run("adversaires parallèles : 0 octet par lot (31 adversaires, 4 travailleurs)", () => ParallelismeScenarios.NoAllocation(LoadSpecs(porscheConfigPath)));
Run("adversaires parallèles : défaillance au plus petit indice (adversaires 7 et 3 non finis, même message qu'en série)", () => ParallelismeScenarios.FaultLowestIndex(LoadSpecs(porscheConfigPath)));
Run("adversaires : grille IA (5 adversaires à AiDriver derrière le joueur, 60 s, états finis, 4 à plus de 450 m)", () => AdversairesScenarios.AiGrid(LoadConfiguration(porscheConfigPath), ReferenceVehicle, LoadSpecs(porscheConfigPath), Sebring()));
Run("collisions : choc frontal (10 m/s face à face, quantité de mouvement, séparation = e × approche, interpénétration)", () => CollisionsScenarios.HeadOn(LoadSpecs(porscheConfigPath), LoadSpecs(VehicleManifest(SecondVehicle))));
Run("collisions : sans contact (à 200 m, identique au bit à voitures indépendantes)", () => CollisionsScenarios.NoContact(LoadSpecs(porscheConfigPath)));
Run("collisions : zéro allocation (5 voitures en contact)", () => CollisionsScenarios.NoAllocation(LoadSpecs(porscheConfigPath)));
Run("rampes clavier, marche arrière et délais au pas fixe", DrivingScenarios.KeyboardRampsAndReverse);
Run("aide clavier selon la surface et fronts du volant", DrivingScenarios.KeyboardSurfaceAndWheelEdges);
Run("direction clavier progressive à haute vitesse", DrivingScenarios.KeyboardSteeringIsProgressive);
Run("plage de rotation base et angle mécanique par véhicule", DrivingScenarios.WheelRotationRangeAdaptsPerVehicle);
Run("calage moteur : rapport engagé, frein tenu, embrayage relâché, sans gaz (Porsche 992)", () => EngineStallScenarios.BrakedWithClutchReleased(LoadSpecs(porscheConfigPath)));
Run("changement de rapport au volant avec convertisseur", DrivingScenarios.TorqueConverterShift);
Run("commandes normalisées et transmission séquentielle", DrivingScenarios.ConfiguredSequential);
Run("rétrogradage séquentiel jusqu’au neutre et à la marche arrière", DrivingScenarios.SequentialDownshiftToReverse);
Run("transmission en H, diagnostic et reconnexion", DrivingScenarios.ConfiguredHPattern);
Run("contrat du solveur natif : mesures de roue et couple de direction", () => SolverContractScenarios.WheelAvailability(LoadSpecs(porscheConfigPath), new FlatTrack(SurfaceType.TarmacDry)));
Run("composition de session : pilote, injection, rejeu et fabrique", () => SessionCompositionScenarios.Verify(LoadConfiguration(porscheConfigPath), LoadSpecs(porscheConfigPath), Sebring()));
Run("assemblage partagé de la piste et de la pose de départ", () => StageSetupScenarios.Verify(VehicleManifest, Sebring()));
Run("terrain : requête par emprise identique au bit et majorant des hauteurs (sondes de caisse)", () => TerrainRegionScenarios.Verify(Sebring()));
// « rejeu de la spéciale indépendant de la cadence de lecture » (StageReplayScenarios sur Sebring) : couvert par « sebring : franchissements… ».
RunFfbPhysics(null);
Run("traitement, rejeu et cycle de vie du retour de force", FfbProcessingScenarios.Verify);
Run("FFB : processeur remplaçable (catalogue, repli, équivalence au bit)", FfbProcessorCatalogScenarios.Verify);
Run("FFB : processeur injecté (runtime simulé, profil, repli)", FfbProcessorCatalogScenarios.VerifyInjected);
Run("runtime DirectInput : cadence configurée, statut et arrêt du travailleur", DirectInputRuntimeScenarios.VerifySimulatedLifecycle);
Bench("boucle pilote : retard des axes par l'image", PilotAxisDelayBench.AxisDelayThroughImage);
Run("axes rapides : équivalence avec la résolution de l'image, canal sans allocation", PilotLoopScenarios.FastAxesMatchImage);
Bench("boucle pilote : retard des axes rapides", PilotAxisDelayBench.AxisDelayThroughFastChannel);
Run("axes rapides : priorités", PilotLoopScenarios.FastAxisPriorities);
Run("temps réel : zéro allocation sur le thread de simulation (session complète)", RealtimeAllocationScenarios.SimulationThread);
Run("temps réel : zéro allocation du worker FFB", RealtimeAllocationScenarios.ForceFeedbackWorker);
Run("temps réel : zéro allocation de la boucle sur la minuterie réelle", () => RealtimeAllocationScenarios.RealDeadlineWaiter(LoadSpecs(porscheConfigPath)));
Run("temps réel : zéro allocation du support de caméra capot (session sans puis avec ConfigureHoodMount)", () => RealtimeAllocationScenarios.HoodMountSession(LoadSpecs(porscheConfigPath)));
Bench("temps réel : peloton de 31 adversaires, tous du mode nouveau, 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs", () => RealtimeBench.Peloton(packagesDirectory, Sebring(), PackMode.AllModern));
Bench("temps réel : peloton de 31 adversaires, grille mixte des quatre voitures, 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs", () => RealtimeBench.Peloton(packagesDirectory, Sebring(), PackMode.Mixed));
Bench("temps réel : peloton de 31 adversaires, tous du mode d'origine (référence de coût), 1 000 Hz, sec puis pluie et gomme, série et 2 travailleurs", () => RealtimeBench.Peloton(packagesDirectory, Sebring(), PackMode.AllHistorical));
Bench("temps réel : pire cas du retard à 1 000 Hz", () => RealtimeBench.WorstCaseLateness(LoadSpecs(porscheConfigPath)));
Bench("Fréquences temps réel par défaut : physique 1 000 Hz et FFB 360 Hz", () => FfbRateBench.DefaultRealtimeRates(LoadSpecs(porscheConfigPath)));
Bench("Fréquence FFB temps réel : 2 000/1 000 Hz un envoi par lot, 400/360 Hz sans lot sauté", () => FfbRateBench.RealtimeFfbRate(LoadSpecs(porscheConfigPath)));
Run("profils, affectations, calibration et reconnexion simulée", ControlsScenarios.Verify);
Run("contrôles : banque d'échantillons sans allocation", ControlsScenarios.VerifySampleBank);
Run("réglages utilisateur par véhicule : FOV, siège, magasin et migration", VehicleSettingsScenarios.Verify);
Run("commandes hors client : réglages du véhicule", CommandMappingScenarios.VehicleSettings);
Run("commandes hors client : commande de conduite", CommandMappingScenarios.DrivingCommand);
Run("tableau de bord : logique des LED, config invalide et config fictive", DashboardScenarios.Logic);
Run("tableau de bord : LED du package Porsche", () => DashboardScenarios.Packages(porscheConfigPath));
Run("tableau de bord : écran amg, chrono et LED de la Mercedes-AMG GT3", () => DashboardScenarios.AmgPackage(VehicleManifest("mercedes_amg_gt3")));
Run("tableau de bord : écran gt3 de la 992 Cup", () => DashboardScenarios.CupPackage(VehicleManifest("porsche_992_gt3_cup")));
Run("tableau de bord : signaux solveur, présentation et mémorisation ABS/TC", () => DashboardScenarios.SignalPath(LoadSpecs(porscheConfigPath)));
Run("point de passage optimal selon la courbe de couple", () => DashboardScenarios.UpshiftPoint(LoadSpecs(porscheConfigPath)));
Run("tableau de bord : seuils de l'état de piste et tendance de pluie", () => DashboardScenarios.RainHudThresholds());
Run("limiteur de vitesse de stand", () => DashboardScenarios.PitLimiter(LoadSpecs(porscheConfigPath)));
Run("tableau de bord : signal rainLight", () => DashboardScenarios.RainLightSignal(LoadSpecs(porscheConfigPath)));
Run("cockpit : niveaux d’aides, répartition de freinage et signaux", () =>
{
    CockpitScenarios.Levels();
    CockpitScenarios.PorscheConfiguration(porscheConfigPath);
    CockpitScenarios.Signals(LoadSpecs(porscheConfigPath));
});
Run("cockpit : 992 Cup sans ABS ni TC", () => CockpitScenarios.CupWithoutAids(VehicleManifest("porsche_992_gt3_cup")));
Run("cockpit : section cockpit, écran et chrono de la Mercedes-AMG GT3", () => CockpitScenarios.AmgConfiguration(VehicleManifest(SecondVehicle)));
Run("cockpit : ABS et antipatinage réglables (Mercedes-AMG GT3)", () => CockpitScenarios.Aids(LoadSpecs(VehicleManifest(SecondVehicle))));
RunTuned("cockpit : modulateur ABS à cycles (Mercedes-AMG GT3)", () => AbsModulatorScenarios.Verify(LoadSpecs(VehicleManifest(SecondVehicle)), VehicleManifest(SecondVehicle), cycleRateTolerance: .25f));
Run("cockpit : répartition de freinage (Mercedes-AMG GT3)", () => CockpitScenarios.BrakeBias(LoadSpecs(VehicleManifest(SecondVehicle))));
Run("cockpit : cartographie de pédale (Mercedes-AMG GT3)", () => CockpitScenarios.ThrottleShape(LoadSpecs(VehicleManifest(SecondVehicle))));
Run("cockpit : cartographies moteur (Mercedes-AMG GT3)", () => CockpitScenarios.EngineMaps(LoadSpecs(VehicleManifest(SecondVehicle))));
Run("cockpit : signaux (Mercedes-AMG GT3)", () => CockpitScenarios.Signals(LoadSpecs(VehicleManifest(SecondVehicle))));
Run("tableau de bord : signaux, point de passage optimal, limiteur de stand, carburant et températures (Mercedes-AMG GT3)", () =>
{
    VehicleSpecs amgSpecs = LoadSpecs(VehicleManifest(SecondVehicle));
    DashboardScenarios.SignalPath(amgSpecs);
    DashboardScenarios.UpshiftPoint(amgSpecs);
    DashboardScenarios.PitLimiter(amgSpecs);
    DashboardScenarios.Fuel(amgSpecs, LoadConfiguration(VehicleManifest(SecondVehicle)));
    DashboardScenarios.EngineThermal(amgSpecs);
});
Run("cockpit : ABS et antipatinage réglables (Porsche 992)", () => CockpitScenarios.Aids(LoadSpecs(porscheConfigPath)));
RunTuned("cockpit : modulateur ABS à cycles (Porsche 992)", () => AbsModulatorScenarios.Verify(LoadSpecs(porscheConfigPath), porscheConfigPath, cycleRateTolerance: .17f)); // Porsche guidée par cinématique : mesuré 16,4 %, tolérance ±17 %
Run("cockpit : répartition de freinage (Porsche 992)", () => CockpitScenarios.BrakeBias(LoadSpecs(porscheConfigPath)));
Run("cockpit : cartographie de pédale (Porsche 992)", () => CockpitScenarios.ThrottleShape(LoadSpecs(porscheConfigPath)));
Run("cockpit : cartographies moteur (Porsche 992)", () => CockpitScenarios.EngineMaps(LoadSpecs(porscheConfigPath)));
Run("cockpit : commandes, réglages par véhicule et transmission au solveur", CockpitScenarios.ControlsAndSettings);
Run("consommation de carburant et voyant de réserve", () => DashboardScenarios.Fuel(LoadSpecs(porscheConfigPath), LoadConfiguration(porscheConfigPath)));
(string, VehicleConfiguration)[] FuelCars() => [("Porsche", LoadConfiguration(porscheConfigPath)), ("Mercedes-AMG GT3", LoadConfiguration(VehicleManifest(SecondVehicle)))];
Run("essence : charge par défaut au demi-plein", () => FuelScenarios.DefaultLoad(FuelCars()));
Run("essence : FuelTankSpecs.At cohérent avec Combine", () => FuelScenarios.TankMatchesCombine(FuelCars()));
Run("essence : charge variable, pilote combiné et refus", () => FuelScenarios.VariableLoad(FuelCars()));
RunTuned("essence : masses de la Porsche à vide et à plein", () => FuelScenarios.Porsche(FuelCars()[0].Item2));
RunTuned("essence : masses de la Mercedes-AMG GT3 à vide et à plein", () => FuelScenarios.Amg(FuelCars()[1].Item2));
Run("températures moteur et alarme", () => DashboardScenarios.EngineThermal(LoadSpecs(porscheConfigPath)));
Run("delta chrono par rapport à la meilleure spéciale", () => DashboardScenarios.LapDelta(Sebring().Course));

// Contrôles propres à chaque circuit livré, dans la même suite (--stage <id> n'exécute que ceux d'un circuit).
string[] stageIds = Directory.Exists(stagesDirectory)
    ? Directory.GetDirectories(stagesDirectory).Where(directory => File.Exists(Path.Combine(directory, "stage.json")))
        .Select(directory => Path.GetFileName(directory)).Order(StringComparer.Ordinal).ToArray()
    : [];
foreach (string stageId in stageIds) RegisterStage(stageId);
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

void RegisterStage(string stageId)
{
    registry.Stage = stageId;
    Lazy<StageSetup> stage = stageId == "sebring" ? sebringStage : new(() => LoadStage(stageId));
    Run($"{stageId} : franchissements chronométrés et rejeu de la spéciale", () =>
    {
        StageSetup setup = stage.Value;
        Console.WriteLine($"  {stageId} : {setup.Course.Road.Length:F1} m, {setup.Terrain.Triangles.Count} triangles");
        StageReplayScenarios.Verify(setup.Course);
    });
    foreach (bool loaded in new[] { false, true })
        Bench($"banc bord de piste {stageId} 1000 Hz {(loaded ? "chargé" : "référence")}",
            () => RealtimeBench.TracksidePilot(LoadSpecs(porscheConfigPath), stage.Value, 1000, loaded, stageId));
    Bench($"banc barrières {stageId} 2 000 Hz : cadence et coût de AdvanceTireBarriers, à l'arrêt puis en roulant", () => RealtimeBench.TireBarrierCost(LoadSpecs(porscheConfigPath), stage.Value, stageId, 2000));
    if (stageId == "sebring")
        Run("vent : IA par orage (tour complet de Sebring en Storm de travers, sans sortie ni abandon)",
            () => WindScenarios.VerifyAiStorm(stage.Value, ReferenceVehicle, LoadSpecs(porscheConfigPath)));
    if (stageId != "sebring") return;
    Run("gomme Sebring : carte de référence et distribution", () => RubberBaselineTool.VerifySebringMap(Sebring(), LoadSpecs(porscheConfigPath)));
    RunTuned("Sebring : chemins, vibreurs, stands et tour à 400 Hz",
        () => SebringScenarios.Verify(Sebring(), LoadSpecs(VehicleManifest(ReferenceVehicle))));
    Run("IA : tour de Sebring piloté par le module d’IA",
        () => AiDriverScenarios.VerifySebring(Sebring(), ReferenceVehicle, LoadSpecs(VehicleManifest(ReferenceVehicle))));
    Run("IA : continuité du braquage à Sebring (vibreurs et bosses compris)",
        () => AiDriverScenarios.VerifySebringSteering(Sebring(), ReferenceVehicle, LoadSpecs(VehicleManifest(ReferenceVehicle))));
    RunTuned("fiche cible comportementale : g latéral établi, freinage 250 à 80 km/h (Porsche 992, bandes estimées)", () =>
        TireTargetSheetScenarios.VerifyGripAndBraking("Porsche 992 GT3 R", LoadSpecs(porscheConfigPath)));
    RunTuned("fiche cible comportementale : tour de Sebring (Porsche 992, bandes estimées)", () =>
        TireTargetSheetScenarios.VerifySebringLap("Porsche 992 GT3 R", LoadSpecs(porscheConfigPath), Sebring(), ReferenceVehicle));
    Run("Sebring : vibrations de l’habitacle sur le premier vibreur en ligne droite", () =>
        CabinVibrationScenarios.Curb(LoadSpecs(VehicleManifest(ReferenceVehicle)), Sebring().Terrain, Sebring().Course.Road, VehicleManifest(ReferenceVehicle)));
    Run("support de caméra capot : vibreur de Sebring", () =>
        CabinVibrationScenarios.HoodMountCurb(LoadSpecs(VehicleManifest(ReferenceVehicle)), Sebring().Terrain, Sebring().Course.Road));
}

void RunFfbPhysics(FfbPhysicsTrace? ffbTrace)
{

    // Construit au premier contrôle qui le demande : l'enregistrement ne charge rien.
    Lazy<FfbPhysicsScenarios> lazyPorsche = new(() => new(LoadSpecs(porscheConfigPath), ffbTrace, 400));
    FfbPhysicsScenarios porsche() => lazyPorsche.Value;
    RunTuned("Porsche 992 GT3 R : couple FFB en virage lent sur asphalte sec à 400 Hz",
        () => porsche().ConstantRadius(SurfaceType.TarmacDry, 24f, 11.5f));
    RunTuned("Porsche 992 GT3 R : couple FFB en virage lent sur asphalte mouillé à 400 Hz",
        () => porsche().ConstantRadius(SurfaceType.TarmacWet, 24f, 8.5f));
    RunTuned("Porsche 992 GT3 R : écrêtage du couple FFB en virage rapide à 400 Hz", () => porsche().FastCornerClipping());
    Run("Porsche 992 GT3 R : couple FFB au début de dérive du train arrière à 400 Hz", () => porsche().RearSlipOnset());
    Run("Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur sec",
        () => porsche().UndersteerAnticipation(SurfaceType.TarmacDry, 24f, 11.5f));
    Run("Porsche 992 GT3 R : le couple physique de l’avant annonce le sous-virage sur mouillé",
        () => porsche().UndersteerAnticipation(SurfaceType.TarmacWet, 24f, 8.5f));
    Run("Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (gauche)", () => porsche().RearBreakawayCue(1f));
    Run("Porsche 992 GT3 R : rappel du décrochage de l’arrière moins de 50 ms après +1° (droite)", () => porsche().RearBreakawayCue(-1f));
    Run("Porsche 992 GT3 R : composante longitudinale du freinage sans ABS nulle sans frein et active au-delà du glissement de saturation", () => porsche().LongitudinalSlipVibration());
    Run("Porsche 992 GT3 R : composantes verticale et longitudinale immobiles voiture arrêtée", () => porsche().CuesSilentAtStandstill());
    foreach (float kmh in new[] { 50f, 150f, 250f })
        Run($"Porsche 992 GT3 R : volant lâché sans oscillation entretenue à {kmh:F0} km/h", () => porsche().ReleasedWheelStability(kmh));
    foreach (float kmh in new[] { 50f, 150f, 250f })
        Run($"Porsche 992 GT3 R : volant lâché stable par la mécanique de direction seule (le processeur n’ajoute plus rien) à {kmh:F0} km/h",
            () => porsche().ReleasedWheelMechanicsOnly(kmh));
    Run("Porsche 992 GT3 R : mesure de la voie physique de l’ABS (niveaux 2, 8, 12 et 0, sec et mouillé)",
        () => FfbPhysicsScenarios.AbsPhysicalPathMeasurement(LoadSpecs(porscheConfigPath), ffbTrace));
    Run("Porsche 992 GT3 R : ABS ressenti au volant (niveaux 2, 8, 12 et 0, arrêtée, 400, 800, 1 000 et 2 000 Hz)",
        () => FfbPhysicsScenarios.AbsFeltAtWheel(LoadSpecs(porscheConfigPath), ffbTrace));
    Run("Porsche 992 GT3 R : FFB en physique pure, efforts longitudinaux (blocage, ABS, patinage) : contenu fréquentiel du couple physique à 400 Hz",
        () => FfbPhysicsScenarios.LongitudinalPhysicalFelt(LoadSpecs(porscheConfigPath), ffbTrace));
    Run("manifeste : la clé physics.steering.cues supprimée est refusée avec un renvoi à la spécification", () =>
    {
        string json = File.ReadAllText(porscheConfigPath).Replace("\"steering\": {", "\"steering\": { \"cues\": { \"roadLongitudinalShare\": 1 },");
        try
        {
            VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
            throw new InvalidOperationException("le manifeste avec physics.steering.cues devait être refusé");
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("physics.steering.cues") && ex.Message.Contains("docs/force-feedback.md")) { }
    });
    Run("Porsche 992 GT3 R : FFB en physique pure, partition exacte du couple (latéral, vertical, longitudinal)", () => porsche().TorquePartition());
    Run("Porsche 992 GT3 R : FFB en physique pure, alignement Mz(α) jusqu’à la limite avant", () => porsche().AlignmentTorqueAB());
    Run("Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (gauche)", () => porsche().SpontaneousCounterSteer(1f));
    Run("Porsche 992 GT3 R : FFB en physique pure, contre-braquage spontané du décrochage arrière (droite)", () => porsche().SpontaneousCounterSteer(-1f));
    Run("Porsche 992 GT3 R : garde de pureté du FFB, consigne = NominalGain × T + mécanique de direction", () => porsche().PurityReport());
    Run("Porsche 992 GT3 R : garde de pureté du FFB, linéarité des curseurs et consigne nulle à l’arrêt", () => porsche().PuritySliders());
    Run("Porsche 992 GT3 R : référence « physique seule » du FFB, rapport des écarts par manœuvre (version actuelle contre physique seule)", () => porsche().PhysicsOnlyReferenceReport());
    Run("Porsche 992 GT3 R : composantes cohérentes entre 400 et 2 000 Hz",
        () => FfbPhysicsScenarios.ComponentsAcrossRates(LoadSpecs(porscheConfigPath), ffbTrace));
    foreach (string textureVehicle in new[] { ReferenceVehicle, "porsche_992_gt3_cup", SecondVehicle, "indycar_2026_road" })
        Run($"texture FFB : {textureVehicle} : allègement, ripage et volant lâché (rapport)",
            () => new FfbPhysicsScenarios(LoadSpecs(VehicleManifest(textureVehicle)), ffbTrace, 1000).TextureReport());
}

// Enregistrement seul : SuiteRunner exécute chaque contrôle dans son propre processus. Bench : mesure du temps réel ou du coût
// (cadences, retards, µs par pas), hors suite bloquante, lancée par --bench ; son verdict dépend de la machine.
void Run(string name, Action test) => registry.Run(name, test);

// Contrôle de réglage : marqueur de chantier présent, l'exception est un ECART, pas un échec.
void RunTuned(string name, Action test) => registry.RunTuned(name, test);

void Bench(string name, Action test) => registry.Bench(name, test);

void RunPowertrain()
{
    // Plan 112, prompt 01 : écrits avant le code, ils échouent tant que l'API des prompts 03 à 07 manque (API absente : …).
    Run("moteur : frottements, M1 FMEP et couple de frottement (4,194 L, 2000 et 9000 tr/min)", PowertrainPhysicsScenarios.FrictionM1);
    Run("moteur : frottements, M2 pompage à gaz fermés (26,700 N·m)", PowertrainPhysicsScenarios.FrictionM2);
    Run("moteur : frottements, M3 charge 1 = T_e et bloc absent = empreintes historiques", () => PowertrainPhysicsScenarios.FrictionM3(packagesDirectory));
    Run("moteur : frottements, M4 combustion coupée (-124,817 N·m)", PowertrainPhysicsScenarios.FrictionM4);
    Run("moteur : frottements, manifeste du bloc friction", () => PowertrainPhysicsScenarios.FrictionManifest(packagesDirectory));
    Run("moteur : wastegate, T1 cibles de pression selon le régime et le push-to-pass", PowertrainPhysicsScenarios.WastegateT1);
    Run("moteur : wastegate, T2 fraction d'un pas (0,0016653)", PowertrainPhysicsScenarios.WastegateT2);
    Run("moteur : wastegate, manifeste du bloc turbo", () => PowertrainPhysicsScenarios.WastegateManifest(packagesDirectory));
    Run("moteur : push-to-pass, P1 quota après 10 s actives", PowertrainPhysicsScenarios.PushToPassP1);
    Run("moteur : push-to-pass, P2 activation refusée sans quota", PowertrainPhysicsScenarios.PushToPassP2);
    Run("moteur : push-to-pass, P3 délai de réactivation", PowertrainPhysicsScenarios.PushToPassP3);
    Run("moteur : push-to-pass, manifeste du bloc pushToPass", () => PowertrainPhysicsScenarios.PushToPassManifest(packagesDirectory));
    Run("hybride : H1 déploiement à 11000 tr/min", PowertrainPhysicsScenarios.HybridH1);
    Run("hybride : H2 récupération à 6000 tr/min", PowertrainPhysicsScenarios.HybridH2);
    Run("hybride : H3 borne basse de l'énergie", PowertrainPhysicsScenarios.HybridH3);
    Run("hybride : H4 batterie pleine, aucune récupération", PowertrainPhysicsScenarios.HybridH4);
    Run("hybride : H5 bilan d'énergie d'un cycle de 20 s", PowertrainPhysicsScenarios.HybridH5);
    Run("hybride : H6 bloc absent = empreintes historiques", () => PowertrainPhysicsScenarios.HybridH6(packagesDirectory));
    Run("hybride : manifeste du bloc hybrid", () => PowertrainPhysicsScenarios.HybridManifest(packagesDirectory));
    Run("freins : thermique, B1 bilan de chaleur du disque", PowertrainPhysicsScenarios.BrakeB1);
    Run("freins : thermique, B2 couple selon la température", PowertrainPhysicsScenarios.BrakeB2);
    Run("freins : thermique, B3 bloc absent = empreintes historiques", () => PowertrainPhysicsScenarios.BrakeB3(packagesDirectory));
    Run("freins : thermique, B4 refroidissement par le vent, jamais sous l'ambiante", PowertrainPhysicsScenarios.BrakeB4);
    Run("freins : thermique, manifeste du bloc brakes.thermal", () => PowertrainPhysicsScenarios.BrakeManifest(packagesDirectory));
}

void RunAero()
{
    Run("aérodynamique GT3 : loi quadratique, masses non suspendues et grip",
        () => AeroScenarios.Loads(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique GT3 : rake, décrochage, roulis, braquage et saut",
        () => AeroScenarios.GroundEffect(LoadSpecs(porscheConfigPath)));
    RunTuned("aérodynamique active : DRS, reset, convergence et allocations",
        () => AeroScenarios.ActiveAndRealtime(LoadSpecs(porscheConfigPath)));
    // Plan 110, prompt 01 : écrits avant le code, ils échouent tant que l'API des prompts 02 à 06 manque (API absente : …).
    Run("aérodynamique : sillage, champ (tableau du contrat, combinaison, bornes x ≤ 0 et x > 150 m)", AeroWakeScenarios.Field);
    Run("aérodynamique : sillage, facteur d'élément s_e = 4 (appui × 0,74022)", () => AeroWakeScenarios.Sensitivity(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : sillage, partage avant/arrière d'une carte", () => AeroWakeScenarios.FrontRearShare(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : sillage, air libre identique au bit", () => AeroWakeScenarios.CleanAirBitwise(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : sillage, grille de deux voitures identique en série et en parallèle", () => AeroWakeScenarios.TwoCarGrid(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : sillage, 0 allocation par pas avec 32 voitures", () => AeroWakeScenarios.NoAllocation32(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : vol, écoulement transversal (563,5 N, vitesse limite 47,573 m/s, symétrie 0°/180°)", () => AeroWakeScenarios.Crossflow(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : roue libre A1 sur véhicule de test à S·Cx connu", () => AeroWakeScenarios.Coastdown(LoadSpecs(porscheConfigPath)));
    Run("aérodynamique : sillage, calibrage A5 2024_porsche_992_gt3_r", () => AeroWakeCalibration.Check("2024_porsche_992_gt3_r", LoadSpecs(VehicleManifest("2024_porsche_992_gt3_r"))));
    Run("aérodynamique : sillage, calibrage A5 mercedes_amg_gt3", () => AeroWakeCalibration.Check("mercedes_amg_gt3", LoadSpecs(VehicleManifest("mercedes_amg_gt3"))));
    Run("aérodynamique : sillage, calibrage A5 porsche_992_gt3_cup", () => AeroWakeCalibration.Check("porsche_992_gt3_cup", LoadSpecs(VehicleManifest("porsche_992_gt3_cup"))));
    Run("aérodynamique : sillage, calibrage A5 indycar_2026_road", () => AeroWakeCalibration.Check("indycar_2026_road", LoadSpecs(VehicleManifest("indycar_2026_road"))));
    Run("vent : advection par voiture (origine, 50 m en aval, calme)", AeroWakeScenarios.Advection);
}

// A/B du pilote (plan 108, prompt 06) : RG_PHYSICS_MODEL=<fichier> pose ce bloc physicsModel sur le manifeste de la voiture de référence ;
// sans la variable, les manifestes livrés sont lus tels quels (mode historique). Voir variants/README.md.
VehicleConfiguration LoadConfiguration(string path) => Path.GetFileName(path) == "vehicle.json" || path.EndsWith(".historique.json", StringComparison.Ordinal)
    ? PhysicsModelVariant.Load(path, ReferenceVehicle) ?? VehicleConfigLoader.LoadPackage(path).Physics
    : VehicleConfigLoader.Load(path);

VehicleSpecs LegacyPorsche() => VehicleKinematicsScenarios.Legacy(porscheConfigPath, VehicleKinematicsScenarios.PorscheLegacy);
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
