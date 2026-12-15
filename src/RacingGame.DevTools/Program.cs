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

if (args.FirstOrDefault() == "--ffb-replay")
    return FfbReplay.Run(args[1..]);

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