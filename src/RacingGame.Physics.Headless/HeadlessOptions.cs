internal readonly record struct HeadlessOptions(string PackagesDirectory, string? ChassisMode,
    string? StagesDirectory, string? StageId, string? FfbTracePath, string? FfbBenchmarkMode, bool AeroOnly, string? LapVehicle = null, string? CalibrateVehicle = null, int TraceDecimation = 1, string? CheckVehicle = null,
    string? AiLapVehicle = null, string? RecordPath = null, string? ReplayInfoPath = null, string? AiMode = null)
{
    public const string Usage = "Usage : RacingGame.Physics.Headless [--vehicles dossier] [--stages dossier] [--stage id | --chassis metrics|cpu|queries | --ffb-trace fichier.csv [--trace-decimation N] | --ffb-benchmark cpu|realtime | --aero verify | --ai-lap vehicule --stage id --record fichier.rgreplay [--ai-mode regular|optimal] | --replay-info fichier.rgreplay]\n" + RacingGame.Physics.Headless.FfbReplay.Usage;

    public static bool TryParse(string[] args, out HeadlessOptions options)
    {
        options = default;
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
        string? aiLap = null;
        string? record = null;
        string? replayInfo = null;
        string? aiMode = null;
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
                case "--check-vehicle" when check is null:
                    check = args[i + 1];
                    break;
                case "--ai-lap" when aiLap is null:
                    aiLap = args[i + 1];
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
        options = new HeadlessOptions(directory ?? DefaultPackagesDirectory(), chassisMode, stages, stage,
            ffbTrace, ffbBenchmark, aeroOnly, lap, calibrate, decimation, check, aiLap, record, replayInfo, aiMode);
        return true;
    }

    private static string DefaultPackagesDirectory()
    {
        string bundledPackages = Path.Combine(AppContext.BaseDirectory, "vehicles");
        if (RacingGame.Physics.Headless.VehicleContractScenarios.PackageFolders(bundledPackages).Length > 0) return bundledPackages;

        string repositoryPackages = Path.Combine(Directory.GetCurrentDirectory(), "src", "RacingGame.Client", "vehicles");
        return Directory.Exists(repositoryPackages)
            ? repositoryPackages
            : bundledPackages;
    }
}
