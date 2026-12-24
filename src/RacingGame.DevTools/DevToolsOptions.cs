namespace RacingGame.DevTools;

/// <summary>Drapeaux des outils purs (plan 125) : un seul mode par lancement.</summary>
internal readonly record struct DevToolsOptions(string PackagesDirectory, string? StagesDirectory, string? StageId, string? FfbBenchmarkMode,
    string? LapVehicle = null, string? RoadFramesStage = null, string? RoadFramesPath = null, string? BankReportStage = null,
    bool AiDiagnose = false, string? DiagnoseVehicle = null, string? ChassisMode = null, string? CheckVehicle = null,
    string? AiLapVehicle = null, string? RecordPath = null, string? ReplayInfoPath = null, string? AiMode = null,
    bool BuildRubberMap = false, int CarLaps = 600, float Spread = .35f, int Seed = 1, bool BuildDrainageMap = false,
    bool ExportMltp = false, string? ExportOut = null, string? CalibrateVehicle = null, string? CalibrateRealVehicle = null,
    string? CalibrateGroup = null, float? WetnessRefMm = null, string? LimitVehicle = null, string? LimitWetCompound = null,
    bool OfftrackCalibration = false, bool DamageReport = false, bool CalibrationReport = false, bool Strict = false)
{
    public const string Usage = "Usage : RacingGame.DevTools [--vehicles dossier] [--stages dossier] [--road-frames id sortie.json | --bank-report id | --ffb-benchmark cpu|realtime [--stage id] | --ai-diagnose --vehicle id --stage id | --lap vehicule --stage id\n"
        + "         | --build-rubber-map --stage id [--car-laps 600] [--spread 0.35] [--seed 1] | --build-drainage-map --stage id | --chassis metrics|cpu|queries\n"
        + "         | --check-vehicle id | --ai-lap vehicule --stage id --record fichier.rgreplay [--ai-mode regular|optimal] | --replay-info fichier.rgreplay\n"
        + "         | --export-mltp --vehicle id --stage id [--out dossier]\n"
        + "         | --calibrate vehicule | --calibrate-real vehicule [--group dry|wet|qss] [--wetness-ref-mm x] | --limit vehicule [--limit-wet composé]\n"
        + "         | --offtrack-calibration | --damage-report [--stage id] | --calibration-report [--vehicle id] [--strict] [--out fichier.tsv]]\n"
        + "         RacingGame.DevTools --write-session ... | --ffb-replay ... | --rf2-replay ...\n" + ReferenceRecordTool.Usage + "\n" + FeelReportTool.Usage + "\n" + PhysicsViewTool.Usage + "\n" + PublicFitTool.Usage + "\n" + FfbReplay.Usage + "\n" + Rf2JournalReplay.Usage + "\n" + RetourTool.Usage;

    public static bool TryParse(string[] args, out DevToolsOptions options)
    {
        options = default;
        bool aiDiagnose = args.Contains("--ai-diagnose", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--ai-diagnose").ToArray();
        bool buildRubberMap = args.Contains("--build-rubber-map", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--build-rubber-map").ToArray();
        bool buildDrainageMap = args.Contains("--build-drainage-map", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--build-drainage-map").ToArray();
        bool exportMltp = args.Contains("--export-mltp", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--export-mltp").ToArray();
        bool offtrackCalibration = args.Contains("--offtrack-calibration", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--offtrack-calibration").ToArray();
        bool damageReport = args.Contains("--damage-report", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--damage-report").ToArray();
        bool calibrationReport = args.Contains("--calibration-report", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--calibration-report").ToArray();
        bool strict = args.Contains("--strict", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--strict").ToArray();
        string? calibrate = null, calibrateReal = null, limit = null, limitWet = null, group = null;
        float? wetnessRefMm = null;
        string? exportOut = null, chassisMode = null, check = null, aiLap = null, record = null, replayInfo = null, aiMode = null;
        int carLaps = 600, seed = 1;
        float spread = .35f;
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
        string? stages = null;
        string? stage = null;
        string? ffbBenchmark = null;
        string? lap = null;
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
                case "--stage" when stage is null && RacingGame.Session.StagePackage.IsId(args[i + 1]):
                    stage = args[i + 1];
                    break;
                case "--ffb-benchmark" when ffbBenchmark is null && (args[i + 1] is "cpu" or "realtime"):
                    ffbBenchmark = args[i + 1];
                    break;
                case "--vehicle" when diagnoseVehicle is null:
                    diagnoseVehicle = args[i + 1];
                    break;
                case "--lap" when lap is null:
                    lap = args[i + 1];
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
                case "--chassis" when chassisMode is null && args[i + 1] is "metrics" or "cpu" or "queries":
                    chassisMode = args[i + 1];
                    break;
                case "--check-vehicle" when check is null:
                    check = args[i + 1];
                    break;
                case "--ai-lap" when aiLap is null:
                    aiLap = args[i + 1];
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
                default:
                    return false;
            }
        }

        // Un seul mode par lancement (--ai-lap et --record vont ensemble).
        int modes = (aiDiagnose ? 1 : 0) + (roadFramesStage is not null ? 1 : 0) + (bankReportStage is not null ? 1 : 0)
            + (ffbBenchmark is not null ? 1 : 0) + (lap is not null ? 1 : 0) + (buildRubberMap ? 1 : 0) + (buildDrainageMap ? 1 : 0)
            + (chassisMode is not null ? 1 : 0) + (check is not null ? 1 : 0) + (aiLap is not null || record is not null ? 1 : 0)
            + (replayInfo is not null ? 1 : 0) + (exportMltp ? 1 : 0) + (calibrate is not null ? 1 : 0) + (calibrateReal is not null ? 1 : 0)
            + (limit is not null ? 1 : 0) + (offtrackCalibration ? 1 : 0) + (damageReport ? 1 : 0) + (calibrationReport ? 1 : 0);
        if (modes != 1) return false;
        // --vehicle va avec --ai-diagnose (et --stage) ou --export-mltp (et --stage, --out), et ne se lit qu'avec eux.
        if (diagnoseVehicle is not null && !(aiDiagnose || exportMltp || calibrationReport)) return false;
        if ((aiDiagnose || exportMltp) && (diagnoseVehicle is null || stage is null)) return false;
        if (exportOut is not null && !exportMltp && !calibrationReport) return false;
        // --strict ne se lit qu'avec --calibration-report ; --limit-wet avec --limit ; --group et --wetness-ref-mm avec --calibrate-real.
        if (strict && !calibrationReport) return false;
        if (limitWet is not null && limit is null) return false;
        if ((group is not null || wetnessRefMm is not null) && calibrateReal is null) return false;
        // --ai-lap et --record vont ensemble, sur un circuit explicite ; --ai-mode ne se lit qu'avec --ai-lap.
        if ((aiLap is null) != (record is null) || (aiLap is not null && stage is null)) return false;
        if (aiMode is not null && aiLap is null) return false;
        // --build-rubber-map et --build-drainage-map lisent un circuit explicite ; --car-laps, --spread et --seed ne se lisent qu'avec le premier.
        if ((buildRubberMap || buildDrainageMap) && stage is null) return false;
        if (!buildRubberMap && (carLaps != 600 || spread != .35f || seed != 1)) return false;
        // --replay-info se lit seul ; --chassis ne lit pas de circuit.
        if (replayInfo is not null && stage is not null) return false;
        if (chassisMode is not null && stage is not null) return false;
        // --lap lit un circuit explicite ; --ffb-benchmark et les exports par circuit n'en lisent pas.
        if (lap is not null && stage is null) return false;
        if ((roadFramesStage is not null || bankReportStage is not null) && stage is not null) return false;
        options = new DevToolsOptions(directory ?? DefaultPackagesDirectory(), stages, stage, ffbBenchmark, lap,
            roadFramesStage, roadFramesPath, bankReportStage, aiDiagnose, diagnoseVehicle, chassisMode, check, aiLap, record,
            replayInfo, aiMode, buildRubberMap, carLaps, spread, seed, buildDrainageMap, exportMltp, exportOut,
            calibrate, calibrateReal, group, wetnessRefMm, limit, limitWet, offtrackCalibration, damageReport, calibrationReport, strict);
        return true;
    }

    internal static string DefaultPackagesDirectory()
    {
        string bundledPackages = Path.Combine(AppContext.BaseDirectory, "vehicles");
        if (Directory.Exists(bundledPackages) && Directory.GetDirectories(bundledPackages).Any(folder => File.Exists(Path.Combine(folder, "vehicle.json")))) return bundledPackages;

        string repositoryPackages = Path.Combine(Directory.GetCurrentDirectory(), "content", "vehicles");
        return Directory.Exists(repositoryPackages)
            ? repositoryPackages
            : bundledPackages;
    }
}