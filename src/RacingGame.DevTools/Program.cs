using System.Text;
using RacingGame.DevTools;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Physics.Track;

// UTF-8 pour que les libellés accentués survivent à la redirection de la sortie.
Console.OutputEncoding = Encoding.UTF8;
HeadlessEnvironment.Apply();

// --write-session : requête de session des scripts tools/godot (SessionWriter).
if (args.FirstOrDefault() == SessionWriter.Flag)
    return SessionWriter.Run(args[1..]);

// --reference-record : réécriture des courses de référence (plan 127).
if (args.Contains(ReferenceRecordTool.Flag, StringComparer.Ordinal))
    return ReferenceRecordTool.Run(args);

// --determinism-report : empreintes de la machine pour les comparer à une autre (plan 137, mesure 5).
if (args.Contains(DeterminismReportTool.Flag, StringComparer.Ordinal))
    return DeterminismReportTool.Run(args);

// --feel-report : ressenti des quatre voitures face à des bandes cibles, en un tableau et un JSON (docs/vehicle-calibration.md).
if (args.Contains(FeelReportTool.Flag, StringComparer.Ordinal))
    return FeelReportTool.Run(args);

// --physics-view : enregistrements de la visualisation 3D de la physique (tools/physics_view/README.md).
if (args.Contains(PhysicsViewTool.Flag, StringComparer.Ordinal))
    return PhysicsViewTool.Run(args);

// --fit-public : calage de la voiture sur les données publiques (docs/calibration-references.md, « Calage sur données publiques »).
if (args.Contains(PublicFitTool.Flag, StringComparer.Ordinal))
    return PublicFitTool.Run(args);

// --ai-rhythm-report : rythme de l'IA, ligne apprise et pluie à Sebring (plan 141, prompt 01).
if (args.Contains(AiRhythmReportTool.Flag, StringComparer.Ordinal))
    return AiRhythmReportTool.Run(args);

// --ai-race-report : course entre IA, scénarios C1 à C5 et R1 à R8 (plans 142 et 144) ; sans --scenario ni --race, affiche l'aide.
if (args.Contains(AiRaceReportTool.Flag, StringComparer.Ordinal))
    return AiRaceReportTool.Run(args);

// --ai-pace-lab : tour de l'IA ventilé par zone contre le QSS (chantier IA, rythme réel).
if (args.Contains(AiPaceLabTool.Flag, StringComparer.Ordinal))
    return AiPaceLabTool.Run(args);

// --limit-probe : enveloppe combinée mesurée (chantier IA, rythme réel).
if (args.Contains(LimitProbeTool.Flag, StringComparer.Ordinal))
    return LimitProbeTool.Run(args);

// --limit-lab : pilote à la limite, mesures (chantier IA, rythme réel).
if (args.Contains(LimitLabTool.Flag, StringComparer.Ordinal))
    return LimitLabTool.Run(args);

// --ai-recompute : mise à jour des IA du jeu, les trois outils suivants enchaînés (tools/ai_learning/README.md).
if (args.Contains(AiRecomputeTool.Flag, StringComparer.Ordinal))
    return AiRecomputeTool.Run(args);

// --ai-lines : lignes apprises du contenu (plan 141, prompt 02).
if (args.Contains(AiLinesTool.Flag, StringComparer.Ordinal))
    return AiLinesTool.Run(args);

// --ai-limit : bloc « pilote à la limite » des lignes du contenu, relançable (plan 143, prompt 04).
if (args.Contains(AiLimitTool.Flag, StringComparer.Ordinal))
    return AiLimitTool.Run(args);

// --ai-envelopes : enveloppes de contenu du pilote à la limite (plan 143, prompt 02).
if (args.Contains(AiEnvelopesTool.Flag, StringComparer.Ordinal))
    return AiEnvelopesTool.Run(args);

// --ai-rhythm-diagnostic : relevés autour de la perte de contrôle de l'IA (plan 141, prompt 01).
if (args.Contains(AiRhythmDiagnosticTool.Flag, StringComparer.Ordinal))
    return AiRhythmDiagnosticTool.Run(args);

// --retour : rejeu d'un signalement fait en jeu et télémétrie autour de l'instant signalé (tools/retours).
if (args.FirstOrDefault() == RetourTool.Flag)
    return RetourTool.Run(args);

if (args.FirstOrDefault() == "--ffb-replay")
    return FfbReplay.Run(args[1..]);

// --rf2-replay : rejoue un tour du journal rFactor 2 avec une voiture du jeu (comparaison du couple au volant).
if (args.Contains("--rf2-replay", StringComparer.Ordinal))
    return Rf2JournalReplay.Run(args);

// --envelope-study : étude de l'enveloppe mesurée d'une voiture (diagnostic, docs/mesures/indycar-enveloppe.md).
if (args.Contains(EnvelopeStudyTool.Flag, StringComparer.Ordinal))
    return EnvelopeStudyTool.Run(args);

if (!DevToolsOptions.TryParse(args, out DevToolsOptions options))
{
    Console.Error.WriteLine(DevToolsOptions.Usage);
    return 2;
}

string packagesDirectory = options.PackagesDirectory;
string siblingStages = Path.GetFullPath(Path.Combine(packagesDirectory, "..", "stages"));
string stagesDirectory = options.StagesDirectory ?? (Directory.Exists(siblingStages)
    ? siblingStages : Path.Combine(AppContext.BaseDirectory, "stages"));

string VehicleManifest(string id) => HarnessLoader.VehicleManifest(packagesDirectory, id);

StageSetup LoadStage(string id) => HarnessLoader.LoadStage(stagesDirectory, id);
CalibrationQss.LoadStage = () => LoadStage("sebring");

if (options.CalibrationReport)
{
    if (!Directory.Exists(packagesDirectory))
    {
        Console.Error.WriteLine($"Dossier des manifestes introuvable : {packagesDirectory}. Indiquez-le avec --vehicles.");
        return 2;
    }
    return CalibrationReportTool.Run(packagesDirectory, options.DiagnoseVehicle, options.Strict, options.ExportOut);
}

if (options.ReplayInfoPath is { } replayInfo)
    return ReplayScenariosTool.Info(replayInfo);

if (options.CheckVehicle is { } checkVehicle)
    return VehicleContractScenariosTool.Check(packagesDirectory, checkVehicle);

if (options is { RoadFramesStage: { } framesStage, RoadFramesPath: { } framesPath })
    return RoadFramesTool.Export(LoadStage(framesStage), framesStage, framesPath);

if (options.BankReportStage is { } bankStage)
    return BankReportTool.Report(LoadStage(bankStage), bankStage);

if (options.BuildRubberMap && options.StageId is { } rubberStage)
    return RubberBaselineTool.Build(LoadStage(rubberStage), HarnessLoader.LoadSpecs(VehicleManifest(HarnessLoader.ReferenceVehicle)),
        Path.Combine(stagesDirectory, rubberStage, "stage.json"), options.CarLaps, options.Spread, options.Seed);

if (options.BuildDrainageMap && options.StageId is { } drainageStage)
    return DrainageMapTool.Build(LoadStage(drainageStage), Path.Combine(stagesDirectory, drainageStage, "stage.json"));

// Spéciale des outils (--lap, --ai-diagnose, --ffb-benchmark, --ai-lap, --export-mltp, --chassis).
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
        ? ReplayScenariosTool.RecordOptimalLap(aiLapVehicle, HarnessLoader.LoadSpecs(vehicleJson), vehicleJson, aiLapStage, importedStage, stageJson, recordPath)
        : ReplayScenariosTool.RecordAiLap(aiLapVehicle, HarnessLoader.LoadSpecs(vehicleJson), vehicleJson, aiLapStage, importedStage, stageJson, recordPath);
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
    VehicleSpecs exportSpecs = HarnessLoader.LoadSpecs(exportJson);
    return MltpExportTool.Run(exportVehicle, in exportSpecs, exportStage, exportStageSetup, options.ExportOut);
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
    return OptimalLapDiagnosis.Run(diagnoseVehicle, HarnessLoader.LoadSpecs(diagnoseJson), diagnoseStage, diagnosisStage);
}

if (options is { LapVehicle: { } lapVehicle, StageId: not null })
{
    if (ToolStage() is not { } lapStage) return 2;
    LapDriverReport.Report(lapStage, HarnessLoader.LoadSpecs(VehicleManifest(lapVehicle)), lapVehicle,
        Path.GetFullPath(Path.Combine("artifacts", "sebring-calibration")));
    return 0;
}

if (options.OfftrackCalibration)
{
    string manifest = VehicleManifest(HarnessLoader.ReferenceVehicle);
    if (!File.Exists(manifest))
    {
        Console.Error.WriteLine($"Véhicule introuvable : {manifest}.");
        return 2;
    }
    SoilScenariosTool.ReportCalibration(HarnessLoader.LoadSpecs(manifest));
    OffTrackGripScenariosTool.ReportCalibration(HarnessLoader.LoadSpecs(manifest));
    return 0;
}

if (options.CalibrateVehicle is { } calibrateVehicle)
{
    VehicleSpecs calibrated = HarnessLoader.LoadSpecs(VehicleManifest(calibrateVehicle));
    CalibrationScenariosTool.Report(calibrateVehicle, calibrated);
    if (Environment.GetEnvironmentVariable("CAL_BALANCE") == "1")
    {
        CalibrationScenariosTool.ReportBalance(calibrated);
        return 0;
    }
    if (Environment.GetEnvironmentVariable("CAL_TRAIL") == "1")
    {
        CalibrationScenariosTool.ReportTrailBrake(calibrated);
        return 0;
    }
    if (calibrated.Abs.HasValue && calibrated.TractionControl.HasValue)
        CalibrationScenarios.VerifyDriverAids(calibrateVehicle, calibrated);
    return 0;
}

if (options.CalibrateRealVehicle is { } calibrateRealVehicle)
{
    if (options.WetnessRefMm is { } wetnessRefMm) CalibrationBenchSetup.WetnessReferenceMeters = wetnessRefMm / 1000f;
    return HandlingBenchScenariosTool.Report(calibrateRealVehicle, HarnessLoader.LoadConfiguration(VehicleManifest(calibrateRealVehicle)), options.CalibrateGroup, id => HarnessLoader.LoadConfiguration(VehicleManifest(id)));
}

if (options.LimitVehicle is { } limitVehicle)
    return options.LimitWetCompound is { } limitWet
        ? LimitBenchScenariosTool.ReportWet(limitVehicle, limitWet, HarnessLoader.LoadConfiguration(VehicleManifest(limitVehicle)))
        : LimitBenchScenariosTool.Report(limitVehicle, HarnessLoader.LoadConfiguration(VehicleManifest(limitVehicle)));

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

if (options.DamageReport)
{
    if (ToolStage() is not { } damageStage) return 2;
    foreach (string damageVehicle in new[] { HarnessLoader.ReferenceVehicle, "mercedes_amg_gt3" })
    {
        Console.WriteLine($"  Dégâts : véhicule {damageVehicle}");
        DamageScenariosTool.Report(damageStage, options.StageId ?? "sebring", damageVehicle, HarnessLoader.LoadSpecs(VehicleManifest(damageVehicle)));
    }
    return 0;
}

if (options.ChassisMode is { } chassisMode)
{
    if (ToolStage() is not { } chassisStage) return 2;
    ChassisContactScenariosTool.Measure(HarnessLoader.LoadSpecs(VehicleManifest(HarnessLoader.ReferenceVehicle)), chassisStage, chassisMode);
    return 0;
}

if (options.FfbBenchmarkMode is { } benchmarkMode)
{
    if (ToolStage() is not { } benchmarkStage) return 2;
    VehicleSpecs benchmarkSpecs = HarnessLoader.LoadSpecs(VehicleManifest(HarnessLoader.ReferenceVehicle));
    if (benchmarkMode == "cpu") FfbPhysicsBenchmark.Run(benchmarkSpecs, benchmarkStage);
    else FfbRealtimeCadenceBenchmark.Run(benchmarkSpecs, benchmarkStage);
    return 0;
}

return 2;