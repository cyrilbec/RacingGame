internal readonly record struct HeadlessOptions(string PackagesDirectory, string? ChassisMode,
    string? StagesDirectory, string? StageId, string? FfbTracePath, string? FfbBenchmarkMode, bool AeroOnly, string? LapVehicle = null, string? CalibrateVehicle = null, int TraceDecimation = 1, string? CheckVehicle = null,
    string? AiLapVehicle = null, string? RecordPath = null, string? ReplayInfoPath = null, string? AiMode = null,
    bool BuildRubberMap = false, int CarLaps = 600, float Spread = .35f, int Seed = 1, bool BuildDrainageMap = false,
    string? CalibrateRealVehicle = null, string? CalibrateGroup = null, float? WetnessRefMm = null, string? LimitVehicle = null, string? LimitWetCompound = null,
    string? RoadFramesStage = null, string? RoadFramesPath = null, string? BankReportStage = null, bool AiDiagnose = false, string? DiagnoseVehicle = null, bool ExportMltp = false, string? ExportOut = null, bool AiOptimalRefine = false, string? TrajectoryPath = null)
{
    public const string Usage = "Usage : RacingGame.Physics.Headless [--vehicles dossier] [--stages dossier] [--bench (banc : temps réel et coût, un contrôle à la fois, verdict propre à la machine)] [--stage id | --build-rubber-map --stage id [--car-laps 600] [--spread 0.35] [--seed 1] | --build-drainage-map --stage id | --road-frames id sortie.json | --bank-report id | --chassis metrics|cpu|queries | --ffb-trace fichier.csv [--trace-decimation N] | --ffb-benchmark cpu|realtime | --aero verify | --ai-lap vehicule --stage id --record fichier.rgreplay [--ai-mode regular|optimal] | --ai-diagnose --vehicle id --stage id | --export-mltp --vehicle id --stage id [--out dossier] | --ai-optimal-refine --vehicle id --stage id --trajectory trajectory.json | --replay-info fichier.rgreplay | --limit vehicule [--limit-wet composé]]\n" + RacingGame.Physics.Headless.FfbReplay.Usage;

    public static bool TryParse(string[] args, out HeadlessOptions options)
    {
        options = default;
        bool buildRubberMap = args.Contains("--build-rubber-map", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--build-rubber-map").ToArray();
        bool buildDrainageMap = args.Contains("--build-drainage-map", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--build-drainage-map").ToArray();
        bool aiDiagnose = args.Contains("--ai-diagnose", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--ai-diagnose").ToArray();
        bool exportMltp = args.Contains("--export-mltp", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--export-mltp").ToArray();
        bool optimalRefine = args.Contains("--ai-optimal-refine", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--ai-optimal-refine").ToArray();
        string? trajectoryPath = null;
        string? exportOut = null;
        string? diagnoseVehicle = null;
        string? roadFramesStage = null, roadFramesPath = null;
        int roadFramesAt = Array.IndexOf(args, "--road-frames");
        if (roadFramesAt >= 0)
        {
            if (roadFramesAt + 2 >= args.Length || !RacingGame.Session.StagePackage.IsId(args[roadFramesAt + 1]) ||
                string.IsNullOrWhiteSpace(args[roadFramesAt + 2])) return false;
            roadFramesStage = args[roadFramesAt + 1];
            roadFramesPath = args[roadFramesAt + 2];
            args = args.Where((_, index) => index < roadFramesAt || index > roadFramesAt + 2).ToArray();
        }
        string? bankReportStage = null;
        int bankReportAt = Array.IndexOf(args, "--bank-report");
        if (bankReportAt >= 0)
        {
            if (bankReportAt + 1 >= args.Length || !RacingGame.Session.StagePackage.IsId(args[bankReportAt + 1])) return false;
            bankReportStage = args[bankReportAt + 1];
            args = args.Where((_, index) => index < bankReportAt || index > bankReportAt + 1).ToArray();
        }
        string? directory = null;
        string? chassisMode = null;
        string? stages = null;
        string? stage = null;
        string? ffbTrace = null;
        string? ffbBenchmark = null;
        bool aeroOnly = false;
        string? lap = null;
        string? calibrate = null;
        string? check = null;
        string? calibrateReal = null;
        string? limit = null;
        string? limitWet = null;
        string? group = null;
        float? wetnessRefMm = null;
        string? aiLap = null;
        string? record = null;
        string? replayInfo = null;
        string? aiMode = null;
        int carLaps = 600, seed = 1;
        float spread = .35f;
        int decimation = 1;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                return false;

            switch (args[i])
            {
                case "--vehicles" when directory is null:
                    directory = args[i + 1];
                    break;
                case "--stages" when stages is null:
                    stages = args[i + 1];
                    break;
                case "--car-laps" when carLaps == 600 && int.TryParse(args[i + 1], out int laps) && laps > 0:
                    carLaps = laps;
                    break;
                case "--spread" when spread == .35f && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedSpread) && float.IsFinite(parsedSpread) && parsedSpread >= 0:
                    spread = parsedSpread;
                    break;
                case "--seed" when seed == 1 && int.TryParse(args[i + 1], out int parsedSeed):
                    seed = parsedSeed;
                    break;
                case "--stage" when stage is null && RacingGame.Session.StagePackage.IsId(args[i + 1]):
                    stage = args[i + 1];
                    break;
                case "--chassis" when chassisMode is null && args[i + 1] is "metrics" or "cpu" or "queries":
                    chassisMode = args[i + 1];
                    break;
                case "--ffb-trace" when ffbTrace is null:
                    ffbTrace = args[i + 1];
                    break;
                case "--ffb-benchmark" when ffbBenchmark is null && (args[i + 1] is "cpu" or "realtime"):
                    ffbBenchmark = args[i + 1];
                    break;
                case "--trace-decimation" when decimation == 1 && int.TryParse(args[i + 1], out int every) && every >= 1:
                    decimation = every;
                    break;
                case "--calibrate" when calibrate is null:
                    calibrate = args[i + 1];
                    break;
                case "--calibrate-real" when calibrateReal is null:
                    calibrateReal = args[i + 1];
                    break;
                case "--limit" when limit is null:
                    limit = args[i + 1];
                    break;
                case "--limit-wet" when limitWet is null:
                    limitWet = args[i + 1];
                    break;
                case "--group" when group is null && args[i + 1] is "dry" or "wet" or "qss":
                    group = args[i + 1];
                    break;
                case "--wetness-ref-mm" when wetnessRefMm is null && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedWetness) && parsedWetness is >= .001f and <= 10f:
                    wetnessRefMm = parsedWetness;
                    break;
                case "--check-vehicle" when check is null:
                    check = args[i + 1];
                    break;
                case "--ai-lap" when aiLap is null:
                    aiLap = args[i + 1];
                    break;
                case "--vehicle" when diagnoseVehicle is null:
                    diagnoseVehicle = args[i + 1];
                    break;
                case "--trajectory" when trajectoryPath is null:
                    trajectoryPath = args[i + 1];
                    break;
                case "--out" when exportOut is null:
                    exportOut = args[i + 1];
                    break;
                case "--record" when record is null:
                    record = args[i + 1];
                    break;
                case "--ai-mode" when aiMode is null && args[i + 1] is "regular" or "optimal":
                    aiMode = args[i + 1];
                    break;
                case "--replay-info" when replayInfo is null:
                    replayInfo = args[i + 1];
                    break;
                case "--lap" when lap is null:
                    lap = args[i + 1];
                    break;
                case "--aero" when !aeroOnly && args[i + 1] == "verify":
                    aeroOnly = true;
                    break;
                default:
                    return false;
            }
        }

        // --ai-diagnose va avec --vehicle et --stage, et seul.
        // --export-mltp va avec --vehicle et --stage (et --out), et seul ; --out ne se lit qu'avec lui.
        if (exportMltp && (aiDiagnose || diagnoseVehicle is null || stage is null || aiLap is not null || record is not null || aiMode is not null || replayInfo is not null ||
            lap is not null || calibrate is not null || check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly ||
            buildRubberMap || buildDrainageMap || roadFramesStage is not null || bankReportStage is not null || limit is not null || calibrateReal is not null)) return false;
        if (exportOut is not null && !exportMltp) return false;
        // --ai-optimal-refine va avec --vehicle, --stage et --trajectory, et seul ; --trajectory ne se lit qu'avec lui.
        if (optimalRefine && (exportMltp || aiDiagnose || diagnoseVehicle is null || stage is null || trajectoryPath is null || aiLap is not null || record is not null || aiMode is not null ||
            replayInfo is not null || lap is not null || calibrate is not null || check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly ||
            buildRubberMap || buildDrainageMap || roadFramesStage is not null || bankReportStage is not null || limit is not null || calibrateReal is not null)) return false;
        if (trajectoryPath is not null && !optimalRefine) return false;
        if (!exportMltp && !optimalRefine && (aiDiagnose != (diagnoseVehicle is not null)) || (aiDiagnose && (stage is null || aiLap is not null || record is not null || aiMode is not null || replayInfo is not null ||
            lap is not null || calibrate is not null || check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly ||
            buildRubberMap || buildDrainageMap || roadFramesStage is not null || bankReportStage is not null || limit is not null || calibrateReal is not null))) return false;
        // --ai-lap et --record vont ensemble, sur un circuit explicite ; --replay-info se lit seul.
        if ((aiLap is null) != (record is null) || (aiLap is not null && stage is null)) return false;
        // --ai-mode ne se lit qu'avec --ai-lap.
        if (aiMode is not null && aiLap is null) return false;
        if (replayInfo is not null && (aiLap is not null || stage is not null || lap is not null || calibrate is not null ||
            check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly)) return false;
        if (aiLap is not null && (lap is not null || calibrate is not null || check is not null || chassisMode is not null ||
            ffbTrace is not null || ffbBenchmark is not null || aeroOnly)) return false;
        if (aeroOnly && (stage is not null || chassisMode is not null ||
            ffbTrace is not null || ffbBenchmark is not null)) return false;
        if (stage is not null && chassisMode is not null) return false;
        if ((ffbTrace is not null || ffbBenchmark is not null) &&
            (stage is not null || chassisMode is not null || (ffbTrace is not null && ffbBenchmark is not null)))
            return false;
        if (buildRubberMap && (stage is null || aiLap is not null || replayInfo is not null || lap is not null || calibrate is not null ||
            check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly)) return false;
        if (buildDrainageMap && (buildRubberMap || stage is null || aiLap is not null || replayInfo is not null || lap is not null || calibrate is not null ||
            check is not null || chassisMode is not null || ffbTrace is not null || ffbBenchmark is not null || aeroOnly)) return false;
        if (!buildRubberMap && (carLaps != 600 || spread != .35f || seed != 1)) return false;
        if (roadFramesStage is not null && (stage is not null || buildRubberMap || buildDrainageMap || aiLap is not null || replayInfo is not null ||
            lap is not null || calibrate is not null || check is not null || chassisMode is not null || ffbTrace is not null ||
            ffbBenchmark is not null || aeroOnly || limit is not null || calibrateReal is not null)) return false;
        if (bankReportStage is not null && (roadFramesStage is not null || stage is not null || buildRubberMap || buildDrainageMap || aiLap is not null ||
            replayInfo is not null || lap is not null || calibrate is not null || check is not null || chassisMode is not null || ffbTrace is not null ||
            ffbBenchmark is not null || aeroOnly || limit is not null || calibrateReal is not null)) return false;
        if (limitWet is not null && limit is null) return false;
        if ((group is not null || wetnessRefMm is not null) && calibrateReal is null) return false;
        options = new HeadlessOptions(directory ?? DefaultPackagesDirectory(), chassisMode, stages, stage,
            ffbTrace, ffbBenchmark, aeroOnly, lap, calibrate, decimation, check, aiLap, record, replayInfo, aiMode,
            buildRubberMap, carLaps, spread, seed, buildDrainageMap, calibrateReal, group, wetnessRefMm, limit, limitWet, roadFramesStage, roadFramesPath, bankReportStage, aiDiagnose, diagnoseVehicle, exportMltp, exportOut, optimalRefine, trajectoryPath);
        return true;
    }

    private static string DefaultPackagesDirectory()
    {
        string bundledPackages = Path.Combine(AppContext.BaseDirectory, "vehicles");
        if (RacingGame.Physics.Headless.VehicleContractScenarios.PackageFolders(bundledPackages).Length > 0) return bundledPackages;

        string repositoryPackages = Path.Combine(Directory.GetCurrentDirectory(), "content", "vehicles");
        return Directory.Exists(repositoryPackages)
            ? repositoryPackages
            : bundledPackages;
    }
}
