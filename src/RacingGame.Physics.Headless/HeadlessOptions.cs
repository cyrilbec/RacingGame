internal readonly record struct HeadlessOptions(string PackagesDirectory,
    string? StagesDirectory, string? StageId, string? FfbTracePath, bool AeroOnly, int TraceDecimation = 1)
{
    public const string Usage = "Usage : RacingGame.Physics.Headless [--vehicles dossier] [--stages dossier] [--bench (banc : temps réel et coût, un contrôle à la fois, verdict propre à la machine)] [--stage id | --ffb-trace fichier.csv [--trace-decimation N] | --aero verify]\n";

    public static bool TryParse(string[] args, out HeadlessOptions options)
    {
        options = default;
        string? directory = null;
        string? stages = null;
        string? stage = null;
        string? ffbTrace = null;
        bool aeroOnly = false;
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
                case "--ffb-trace" when ffbTrace is null:
                    ffbTrace = args[i + 1];
                    break;
                case "--trace-decimation" when decimation == 1 && int.TryParse(args[i + 1], out int every) && every >= 1:
                    decimation = every;
                    break;
                case "--aero" when !aeroOnly && args[i + 1] == "verify":
                    aeroOnly = true;
                    break;
                default:
                    return false;
            }
        }

        if (aeroOnly && (stage is not null || ffbTrace is not null)) return false;
        if (ffbTrace is not null && stage is not null) return false;
        options = new HeadlessOptions(directory ?? DefaultPackagesDirectory(), stages, stage,
            ffbTrace, aeroOnly, decimation);
        return true;
    }

    private static string DefaultPackagesDirectory()
    {
        string bundledPackages = Path.Combine(AppContext.BaseDirectory, "vehicles");
        if (RacingGame.Harness.VehiclePackages.PackageFolders(bundledPackages).Length > 0) return bundledPackages;

        string repositoryPackages = Path.Combine(Directory.GetCurrentDirectory(), "content", "vehicles");
        return Directory.Exists(repositoryPackages)
            ? repositoryPackages
            : bundledPackages;
    }
}
