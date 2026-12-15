namespace RacingGame.DevTools;

/// <summary>Drapeaux des outils purs (plan 125) : un seul mode par lancement.</summary>
internal readonly record struct DevToolsOptions(string PackagesDirectory, string? StagesDirectory, string? StageId, string? FfbBenchmarkMode,
    string? LapVehicle = null, string? RoadFramesStage = null, string? RoadFramesPath = null, string? BankReportStage = null,
    bool AiDiagnose = false, string? DiagnoseVehicle = null)
{
    public const string Usage = "Usage : RacingGame.DevTools [--vehicles dossier] [--stages dossier] [--road-frames id sortie.json | --bank-report id | --ffb-benchmark cpu|realtime [--stage id] | --ai-diagnose --vehicle id --stage id | --lap vehicule --stage id]\n"
        + "         RacingGame.DevTools --write-session ... | --ffb-replay ...\n" + FfbReplay.Usage;

    public static bool TryParse(string[] args, out DevToolsOptions options)
    {
        options = default;
        bool aiDiagnose = args.Contains("--ai-diagnose", StringComparer.Ordinal);
        args = args.Where(argument => argument != "--ai-diagnose").ToArray();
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
                default:
                    return false;
            }
        }

        // Un seul mode par lancement.
        int modes = (aiDiagnose ? 1 : 0) + (roadFramesStage is not null ? 1 : 0) + (bankReportStage is not null ? 1 : 0)
            + (ffbBenchmark is not null ? 1 : 0) + (lap is not null ? 1 : 0);
        if (modes != 1) return false;
        // --ai-diagnose va avec --vehicle et --stage, et seul ; --vehicle ne se lit qu'avec lui.
        if (aiDiagnose != (diagnoseVehicle is not null) || (aiDiagnose && stage is null)) return false;
        // --lap lit un circuit explicite ; --ffb-benchmark et les exports par circuit n'en lisent pas.
        if (lap is not null && stage is null) return false;
        if ((roadFramesStage is not null || bankReportStage is not null) && stage is not null) return false;
        options = new DevToolsOptions(directory ?? DefaultPackagesDirectory(), stages, stage, ffbBenchmark, lap,
            roadFramesStage, roadFramesPath, bankReportStage, aiDiagnose, diagnoseVehicle);
        return true;
    }

    private static string DefaultPackagesDirectory()
    {
        string bundledPackages = Path.Combine(AppContext.BaseDirectory, "vehicles");
        if (Directory.Exists(bundledPackages) && Directory.GetDirectories(bundledPackages).Any(folder => File.Exists(Path.Combine(folder, "vehicle.json")))) return bundledPackages;

        string repositoryPackages = Path.Combine(Directory.GetCurrentDirectory(), "content", "vehicles");
        return Directory.Exists(repositoryPackages)
            ? repositoryPackages
            : bundledPackages;
    }
}