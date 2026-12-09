using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Preuves du tour optimal (plan 97, <c>contrat-preuve.md</c>). Les contrôles sur fichier lisent les
/// <c>content/stages/&lt;circuit&gt;/ai/&lt;voiture&gt;.optimal.json</c> commités et ne lancent jamais Python ; ils échouent tant que le
/// fichier du couple est absent. « Ancien mode identique » compare le mode d'apprentissage aux valeurs relevées avant le plan.
/// </summary>
internal static class TourOptimalScenarios
{
    public const double MaxGapToTheoretical = .02;
    public const double MaxLocalGainSeconds = .05;
    public const int PerturbationCount = 12;
    public const float SegmentMeters = 40f;

    /// <summary>Couples de référence : voiture, circuit.</summary>
    public static readonly (string Vehicle, string Stage)[] ReferenceCouples =
        [("2024_porsche_992_gt3_r", "sebring"), ("mercedes_amg_gt3", "sebring")];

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

    private static string OptimalPath(string stagesDirectory, string stage, string vehicle) => OptimalTrajectoryFile.PathFor(stagesDirectory, stage, vehicle);

    private static OptimalTrajectory LoadRequired(string stagesDirectory, string stage, string vehicle)
    {
        string path = OptimalPath(stagesDirectory, stage, vehicle);
        Require(File.Exists(path), $"fichier absent : {path} (écrit par --ai-optimal-refine, prompts 08-10)");
        return OptimalTrajectoryFile.Load(path);
    }

    /// <summary>Le tour du fichier rejoué par le pilote à anticipation (prompt 07) : valide, temps au bit près.</summary>
    private static LapRun Replay(OptimalTrajectory trajectory, StageSetup stage, in VehicleSpecs specs) =>
        throw new NotImplementedException("le pilote à anticipation (prompt 07) n'existe pas encore : rejeu impossible");

    public static void VerifyGap(string vehicle, string stageId, StageSetup stage, in VehicleSpecs specs, string stagesDirectory)
    {
        OptimalTrajectory file = LoadRequired(stagesDirectory, stageId, vehicle);
        WarnRevision(file, vehicle, stageId);
        LapRun run = Replay(file, stage, in specs);
        Require(run.Valid, $"{vehicle}, {stageId} : le tour rejoué doit être valide (limites respectées {run.LimitsRespected}, portes dans l'ordre {run.GatesInOrder})");
        Require(run.Seconds == file.LapSeconds, $"{vehicle}, {stageId} : le tour rejoué ({run.Seconds:R} s) doit égaler celui du fichier ({file.LapSeconds:R} s) au bit près");
        double gap = run.Seconds / file.TheoreticalLapSeconds - 1;
        Require(gap <= MaxGapToTheoretical,
            $"{vehicle}, {stageId} : écart au théorique {gap:P2} au-delà de {MaxGapToTheoretical:P0} ({run.Seconds:F2} s pour {file.TheoreticalLapSeconds:F2} s)");
        Console.WriteLine($"PASS  tour optimal : écart au théorique ({vehicle}, {stageId}) : {gap:P2}, {run.Seconds:F2} s pour {file.TheoreticalLapSeconds:F2} s");
    }

    /// <summary>Perturbation du contrat d'affinage : un tronçon de 40 m, un paramètre, un sens.</summary>
    public enum PerturbationKind { LineOffset, SpeedFactor, BrakePoint }
    public readonly record struct Perturbation(int Segment, PerturbationKind Kind, int Sign);

    /// <summary>Tire <see cref="PerturbationCount"/> perturbations distinctes (graine donnée) parmi tronçons × paramètres × sens ; ordre de tirage conservé.</summary>
    public static IReadOnlyList<Perturbation> DrawPerturbations(double lapLengthMeters, int seed)
    {
        int segments = Math.Max(1, (int)Math.Ceiling(lapLengthMeters / SegmentMeters));
        Random random = new(seed);
        HashSet<Perturbation> drawn = [];
        List<Perturbation> list = [];
        while (list.Count < PerturbationCount)
        {
            Perturbation p = new(random.Next(segments), (PerturbationKind)random.Next(3), random.Next(2) == 0 ? -1 : 1);
            if (drawn.Add(p)) list.Add(p);
        }
        return list;
    }

    /// <summary>Tour rejoué avec la perturbation appliquée à la trajectoire (prompt 09 : même pilote, un paramètre décalé).</summary>
    private static double PerturbedSeconds(OptimalTrajectory trajectory, Perturbation perturbation, StageSetup stage, in VehicleSpecs specs) =>
        throw new NotImplementedException("la perturbation d'une trajectoire (prompts 07 et 09) n'existe pas encore");

    public static void VerifyLocalOptimum(string vehicle, string stageId, StageSetup stage, in VehicleSpecs specs, string stagesDirectory)
    {
        OptimalTrajectory file = LoadRequired(stagesDirectory, stageId, vehicle);
        WarnRevision(file, vehicle, stageId);
        double best = 0;
        foreach (Perturbation p in DrawPerturbations(stage.Course.Road.Length, 0))
        {
            double gain = file.LapSeconds - PerturbedSeconds(file, p, stage, in specs);
            best = Math.Max(best, gain);
            Require(gain <= MaxLocalGainSeconds, $"{vehicle}, {stageId} : la perturbation {p} gagne {gain:F3} s (au plus {MaxLocalGainSeconds} s)");
        }
        Console.WriteLine($"PASS  tour optimal : optimum local ({vehicle}, {stageId}) : {PerturbationCount} perturbations, meilleur gain {best:F3} s");
    }

    public static void VerifyP1Reference(string stagesDirectory)
    {
        OptimalTrajectory file = LoadRequired(stagesDirectory, "sebring", "2024_porsche_992_gt3_r");
        // À RECALIBRER : la fenêtre [99 ; 103] s était celle du tour d'Imola (4,9 km) ; celle de Sebring (5,8 km) est provisoire, à fixer sur le premier .optimal.json produit.
        Require(file.LapSeconds is >= 100 and <= 125, $"GT3 R, Sebring : tour de {file.LapSeconds:F2} s hors de [100 ; 125] s");
        Console.WriteLine($"PASS  tour optimal : référence P1 (GT3 R, Sebring : {file.LapSeconds:F2} s)");
    }

    public static void VerifyUpToDate(string stagesDirectory, string packagesDirectory)
    {
        List<string> missing = [];
        foreach ((string vehicle, string stage) in ReferenceCouples)
            if (!File.Exists(OptimalPath(stagesDirectory, stage, vehicle))) missing.Add(OptimalPath(stagesDirectory, stage, vehicle));
        Require(missing.Count == 0, "fichiers absents : " + string.Join(", ", missing));
        int checkedFiles = 0;
        foreach (string path in Directory.GetFiles(stagesDirectory, "*.optimal.json", SearchOption.AllDirectories))
        {
            OptimalTrajectory file = OptimalTrajectoryFile.Load(path);
            string expected = OptimalTrajectoryFile.ComputeSourceHash(Path.Combine(packagesDirectory, file.VehicleId, "vehicle.json"),
                Path.Combine(stagesDirectory, file.StageId, "stage.json"));
            Require(file.SourceHash == expected, $"{path} : empreinte périmée ({file.SourceHash} au lieu de {expected}) ; relancer --ai-optimal-refine");
            WarnRevision(file, file.VehicleId, file.StageId);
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
