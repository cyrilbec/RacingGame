internal readonly record struct HeadlessOptions(string PackagesDirectory,
    string? StagesDirectory, string? StageId, string? FfbTracePath, bool AeroOnly, string? CalibrateVehicle = null, int TraceDecimation = 1,
    string? CalibrateRealVehicle = null, string? CalibrateGroup = null, float? WetnessRefMm = null, string? LimitVehicle = null, string? LimitWetCompound = null)
{
    public const string Usage = "Usage : RacingGame.Physics.Headless [--vehicles dossier] [--stages dossier] [--bench (banc : temps réel et coût, un contrôle à la fois, verdict propre à la machine)] [--stage id | --ffb-trace fichier.csv [--trace-decimation N] | --aero verify | --limit vehicule [--limit-wet composé]]\n";

    public static bool TryParse(string[] args, out HeadlessOptions options)
    {
        options = default;
        string? directory = null;
        string? stages = null;
        string? stage = null;
        string? ffbTrace = null;
        bool aeroOnly = false;
        string? calibrate = null;
        string? calibrateReal = null;
        string? limit = null;
        string? limitWet = null;
        string? group = null;
        float? wetnessRefMm = null;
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
                case "--aero" when !aeroOnly && args[i + 1] == "verify":
                    aeroOnly = true;
                    break;
                default:
                    return false;
            }
        }

        if (aeroOnly && (stage is not null || ffbTrace is not null)) return false;
        if (ffbTrace is not null && stage is not null) return false;
        if (limitWet is not null && limit is null) return false;
        if ((group is not null || wetnessRefMm is not null) && calibrateReal is null) return false;
        options = new HeadlessOptions(directory ?? DefaultPackagesDirectory(), stages, stage,
            ffbTrace, aeroOnly, calibrate, decimation, calibrateReal, group, wetnessRefMm, limit, limitWet);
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
