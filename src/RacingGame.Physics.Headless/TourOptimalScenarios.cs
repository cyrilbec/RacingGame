using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Vérifie les empreintes des fichiers de trajectoire présents hors Sebring et les temps du mode d'apprentissage sur les circuits synthétiques.
/// </summary>
internal static class TourOptimalScenarios
{
    /// <summary>Tour de l'ancien mode (<see cref="OptimalLapMethod.Learning"/>, options par défaut, horloge figée) : bits du temps en secondes, recalés après le plan 98 (pneus thermiques : ovale 27,370 → 28,165 s, spéciale 17,885 → 17,684 s).</summary>
    private const long OvalLapBits = 0x403C2A2617A7AAD0, OvalRegularBits = 0x403E78412D2F2F14, ChicaneLapBits = 0x4031AF15EDCB3D74, ChicaneRegularBits = 0x4032C82FF24829F2;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // ---- Ancien mode identique ----

    public static void VerifyLegacyIdentical(string id, in VehicleSpecs specs)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        OptimalLapOptions options = new() { Clock = new VirtualClock() };
        Require(options.Method == OptimalLapMethod.Learning, "la méthode par défaut doit être l'apprentissage");
        List<string> failures = [];
        foreach ((string name, StageSetup stage, long lapBits, long regularBits) in new[]
                 { ("ovale", SyntheticStage.Oval(), OvalLapBits, OvalRegularBits), ("spéciale en ligne", SyntheticStage.Chicane(), ChicaneLapBits, ChicaneRegularBits) })
        {
            OptimalLapResult r = OptimalLapSearch.Run(stage, in specs, capability, options);
            long gotLap = BitConverter.DoubleToInt64Bits(r.LapSeconds), gotRegular = BitConverter.DoubleToInt64Bits(r.RegularSeconds);
            Console.WriteLine($"  {name} : tour {r.LapSeconds:R} s (0x{gotLap:X16}), régulier {r.RegularSeconds:R} s (0x{gotRegular:X16}), {r.Iterations} itérations, {r.Evaluations} tours");
            Require(r.Trajectory is null, $"{name} : le mode d'apprentissage ne doit pas porter de trajectoire");
            if (!(gotLap == lapBits && gotRegular == regularBits)) failures.Add($"{name} : tour {r.LapSeconds:R} s (0x{gotLap:X16}) et régulier {r.RegularSeconds:R} s (0x{gotRegular:X16}) attendus à 0x{lapBits:X16} et 0x{regularBits:X16}");
        }
        Require(failures.Count == 0, string.Join(" ; ", failures));
        Console.WriteLine("PASS  tour optimal : ancien mode identique (ovale et spéciale en ligne, temps au bit près)");
    }

    // ---- Fichiers ----

    public static void VerifyUpToDate(string stagesDirectory, string packagesDirectory)
    {
        int checkedFiles = 0;
        string sebringDirectory = $"sebring{Path.DirectorySeparatorChar}";
        foreach (string path in Directory.GetFiles(stagesDirectory, "*.optimal.json", SearchOption.AllDirectories))
        {
            if (Path.GetRelativePath(stagesDirectory, path).StartsWith(sebringDirectory, StringComparison.OrdinalIgnoreCase)) continue;
            OptimalTrajectory file = OptimalTrajectoryFile.Load(path);
            string expected = OptimalTrajectoryFile.ComputeSourceHash(Path.Combine(packagesDirectory, file.VehicleId, "vehicle.json"),
                Path.Combine(stagesDirectory, file.StageId, "stage.json"));
            Require(file.SourceHash == expected, $"{path} : empreinte périmée ({file.SourceHash} au lieu de {expected}) ; relancer --ai-optimal-refine");
            WarnRevision(file, file.VehicleId, file.StageId);
            // Un fichier conduit dans un autre mode de calcul que celui de la voiture est ignoré (régénéré pour cette voiture seulement).
            string vehicleManifest = Path.Combine(packagesDirectory, file.VehicleId, "vehicle.json");
            string current = PhysicsModelSignature.Build([new PhysicsModelCar(file.VehicleId,
                PhysicsModelConfiguration.RevisionOf(VehicleConfigLoader.LoadPackage(vehicleManifest).Physics))]);
            if (!OptimalTrajectoryFile.IsUsable(file, current, out string? ignored)) Console.WriteLine($"AVERT  {ignored}");
            checkedFiles++;
        }
        Console.WriteLine($"PASS  tour optimal : fichiers à jour ({checkedFiles} fichiers)");
    }

    private static void WarnRevision(OptimalTrajectory file, string vehicle, string stage)
    {
        if (file.SolverRevision != SolverRevision.Current)
            Console.WriteLine($"AVERT  tour optimal : {vehicle}, {stage} : révision du solveur {file.SolverRevision} au lieu de {SolverRevision.Current} ; relancer --ai-optimal-refine");
    }
}
