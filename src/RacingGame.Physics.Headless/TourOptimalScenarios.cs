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
        [("2024_porsche_992_gt3_r", "imola_2024"), ("mercedes_amg_gt3", "sebring")];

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

    // ---- Suivi brut de la trajectoire du solveur (pilote à anticipation, sans apprentissage) ----

    /// <summary>
    /// Facteur de vitesse du suivi brut : 72 % de la vitesse de référence (décision de l'utilisateur : le plus haut facteur de 0,7 à 0,8 qui passe,
    /// mesuré sur Sebring ; 0,75 échoue pour la Porsche, 90 % sort de la piste : le solveur exploite une dérive que l'anticipation ne reproduit pas).
    /// </summary>
    public const float RawSpeedFactor = .72f;
    /// <summary>
    /// Marge de couloir de ce contrôle seulement : la ligne du solveur longe les limites, le moindre écart de suivi invaliderait le tour ; elle est
    /// ramenée de 1 m à l'intérieur de chaque limite. Les tolérances des autres contrôles ne changent pas.
    /// </summary>
    public const float RawLineInsetMeters = 1f;
    public const double MaxRawLateralRmsMeters = .5;

    /// <summary>Enveloppe du pilote : écart latéral quadratique sur le tour chronométré et octets alloués dans <see cref="AiDriver.GetCommand"/>.</summary>
    private sealed class FollowingProbe(AiDriver driver, int warmupLaps) : IDriverCommandSource
    {
        private const int SkippedCalls = 1000;
        private long _calls;
        private double _sumSquares;
        public int Samples { get; private set; }
        /// <summary>Dernier passage à chaque nœud : vitesse, écart signé, volant, gaz, frein (diagnostic d'un échec).</summary>
        public (float Speed, float Offset, float Wheel, float Throttle, float Brake, float Heading, float Yaw)[] Last { get; } = new (float, float, float, float, float, float, float)[driver.Line.Corridor.Count];
        public long AllocatedBytes { get; private set; }
        public double Rms => Samples > 0 ? Math.Sqrt(_sumSquares / Samples) : double.NaN;

        public bool ReadsSharedTrackState => driver.ReadsSharedTrackState;
        public void Reset() => driver.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = driver.GetCommand(in step, in observation);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (++_calls > SkippedCalls) AllocatedBytes += allocated;
            Last[driver.NodeIndex] = (observation.Kinematics?.LinearVelocityMps.Length() ?? 0f, driver.OffLineMeters, inputs.SteeringWheelAngleRad, inputs.Throttle, inputs.Brake, driver.HeadingErrorRad, driver.YawErrorRadPerSec);
            if (driver.LoopsCompleted == warmupLaps + 1)
            {
                _sumSquares += (double)driver.OffLineMeters * driver.OffLineMeters;
                Samples++;
            }
            return inputs;
        }
    }

    /// <summary>
    /// Le <c>trajectory.json</c> du solveur (contrat-trajectoire.md) rejoué sans apprentissage par le pilote à anticipation à {RawSpeedFactor} de ses vitesses (72 %, ligne rentrée de 1 m) :
    /// tour valide, écart latéral quadratique sous 0,5 m, aucune allocation dans <see cref="AiDriver.GetCommand"/>. Fichier absent : AVERT.
    /// </summary>
    public static void VerifyRawFollowing(string vehicle, string stageId, StageSetup stage, in VehicleSpecs specs, string artifactsDirectory)
    {
        string path = Path.Combine(artifactsDirectory, "optimal", stageId, vehicle, "trajectory.json");
        if (!File.Exists(path))
        {
            Console.WriteLine($"AVERT  tour optimal : suivi brut ({vehicle}, {stageId}) : {Path.GetFullPath(path)} absent ; à régénérer (prompt 05, tools/ai/optimal_lap), contrôle non effectué");
            return;
        }
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicle, in specs);
        OptimalLapOptions options = new();
        DrivableCorridor corridor = new(stage, options.Limits.ToCorridorOptions(in specs, options.Corridor));
        OptimalTrajectory trajectory = MltpExport.ReadTrajectory(path, corridor, in specs, capability, RawLineInsetMeters);
        AiDriver driver = new(in specs, trajectory, corridor, RawSpeedFactor);
        Require(driver.HasTrajectory, "le pilote construit sur une trajectoire doit être en mode trajectoire");
        int warm = corridor.IsLoop ? options.WarmupLaps : 0;
        FollowingProbe probe = new(driver, warm);
        LapRun run = LapSimulation.Run(stage, in specs, driver, warm, new LapRunOptions { TireStart = TireStartConditions.Optimal(in specs, 20f) }, probe);
        Console.WriteLine($"  {vehicle}, {stageId} : tour {run.Seconds:F3} s (théorique {trajectory.TheoreticalLapSeconds:F3} s), valide {run.Valid} (fini {run.Finished}, limites {run.LimitsRespected}, dépassement {run.MaxLimitExcessMeters:F2} m), " +
            $"écart de ligne {probe.Rms:F3} m rms, {run.MaxOffLineMeters:F2} m max, {probe.AllocatedBytes} octets alloués");
        if (run.Finished && !run.LimitsRespected)
            foreach (int k in Enumerable.Range(0, corridor.Count).OrderByDescending(k => run.Nodes.LimitExcessMeters[k]).Take(8))
                Console.WriteLine($"    nœud {k} : dépassement {run.Nodes.LimitExcessMeters[k]:F2} m, écart {run.Nodes.OffLineMeters[k]:F2} m, rapport de vitesse {run.Nodes.SpeedRatio[k]:F2}, v réf {trajectory.TargetSpeedMps[k] * RawSpeedFactor:F1} m/s, ligne {trajectory.LineOffsetsMeters[k]:F2} m dans [{corridor.LowerOffset(k):F2} ; {corridor.UpperOffset(k):F2}]");
        if (run.FailureNode >= 0)
            for (int k = Math.Max(0, run.FailureNode - 30); k <= run.FailureNode; k += 2)
                Console.WriteLine($"    nœud {k} : v réf {trajectory.TargetSpeedMps[k] * RawSpeedFactor:F1} m/s, v {probe.Last[k].Speed:F1}, écart {probe.Last[k].Offset:F2} m, volant {probe.Last[k].Wheel:F3} (ff {trajectory.SteerFeedforwardRad[k]:F3}), gaz {probe.Last[k].Throttle:F2} (ff {trajectory.LongitudinalFeedforward[k]:F2}), frein {probe.Last[k].Brake:F2}, cap {probe.Last[k].Heading:F2}, lacet {probe.Last[k].Yaw:F2}");
        Require(run.Valid, $"{vehicle}, {stageId} : le tour sans apprentissage à {RawSpeedFactor:P0} de v_ref doit être valide (fini {run.Finished} : {run.FailureReason} au nœud {run.FailureNode}, limites respectées {run.LimitsRespected})");
        Require(probe.Rms < MaxRawLateralRmsMeters, $"{vehicle}, {stageId} : écart latéral {probe.Rms:F3} m rms au-delà de {MaxRawLateralRmsMeters} m");
        Require(probe.AllocatedBytes == 0, $"{vehicle}, {stageId} : GetCommand a alloué {probe.AllocatedBytes} octets (0 attendu)");
        Console.WriteLine($"PASS  tour optimal : suivi brut ({vehicle}, {stageId}) : {run.Seconds:F2} s à {RawSpeedFactor:P0} de v_ref, {probe.Rms:F3} m rms");
    }

    // ---- Fichiers ----

    private static string OptimalPath(string stagesDirectory, string stage, string vehicle) => OptimalTrajectoryFile.PathFor(stagesDirectory, stage, vehicle);

    private static OptimalTrajectory LoadRequired(string stagesDirectory, string stage, string vehicle)
    {
        string path = OptimalPath(stagesDirectory, stage, vehicle);
        Require(File.Exists(path), $"fichier absent : {path} (écrit par --ai-optimal-refine, prompts 08-10)");
        return OptimalTrajectoryFile.Load(path);
    }

    /// <summary>Le tour du fichier rejoué par le pilote à anticipation (prompt 07) : mêmes pneus, même échauffement que l'apprentissage (temps au bit près).</summary>
    internal static LapRun Replay(OptimalTrajectory trajectory, StageSetup stage, in VehicleSpecs specs)
    {
        OptimalLapOptions options = new();
        DrivableCorridor corridor = new(stage, options.Limits.ToCorridorOptions(in specs, options.Corridor));
        AiDriver driver = new(in specs, trajectory, corridor);
        int warm = corridor.IsLoop ? OptimalTrajectoryFile.WarmupLaps : 0;
        return LapSimulation.Run(stage, in specs, driver, warm, new LapRunOptions { TireStart = TireStartConditions.Optimal(in specs, 20f) });
    }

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
        OptimalTrajectory file = LoadRequired(stagesDirectory, "imola_2024", "2024_porsche_992_gt3_r");
        Require(file.LapSeconds is >= 111 and <= 123.1, $"GT3 R, Imola : tour de {file.LapSeconds:F2} s hors de [111 ; 123,1] s (quasi-statique de la ligne 120,712 s, prompt 01)");
        Console.WriteLine($"PASS  tour optimal : référence P1 (GT3 R, Imola : {file.LapSeconds:F2} s)");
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
