using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>--ai-optimal-refine --vehicle id --stage id --trajectory trajectory.json</c> : lit la trajectoire du solveur (<c>mltp.py</c>), l'apprend par
/// <see cref="IterativeLearning"/> (prompt 08) et écrit <c>content/stages/&lt;circuit&gt;/ai/&lt;voiture&gt;.optimal.json</c> (<c>localOptimality.sweeps</c> = 0 :
/// l'affinage local est le prompt 09). Rapporte par tour : temps, écart quadratique de ligne et de vitesse, validité.
/// </summary>
internal static class OptimalRefine
{
    /// <summary>Marge de couloir de départ, comme le suivi brut (contrat-trajectoire.md).</summary>
    public const float StartInsetMeters = TourOptimalScenarios.RawLineInsetMeters;
    private const float SectionMeters = 200f;

    public static int Run(string vehicleId, in VehicleSpecs specs, string vehicleJson, string stageId, StageSetup stage, string stageJson, string trajectoryPath, string stagesDirectory)
    {
        if (!File.Exists(trajectoryPath))
        {
            Console.Error.WriteLine($"Trajectoire introuvable : {trajectoryPath}.");
            return 2;
        }
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        OptimalLapOptions lapOptions = new();
        DrivableCorridor corridor = new(stage, lapOptions.Limits.ToCorridorOptions(in specs, lapOptions.Corridor));
        OptimalTrajectory raw = MltpExport.ReadTrajectory(trajectoryPath, corridor, in specs, capability, StartInsetMeters);
        Console.WriteLine($"{vehicleId}, {stageId} : théorique {raw.TheoreticalLapSeconds:F3} s, {corridor.Count} nœuds, {corridor.LengthMeters:F0} m");

        DateTime start = DateTime.UtcNow;
        IterativeLearningOptions options = new()
        {
            Progress = s => Console.WriteLine($"  tour {s.Lap,2} v {s.SpeedFraction:F2} : {(s.Seconds > 0 ? s.Seconds.ToString("F3") : "  -  ")} s, ligne {s.LateralRmsMeters:F3} m rms, vitesse {s.SpeedRms:P2} rms, " +
                $"valide {s.Valid}{(s.FailureReason is { } r ? $" ({r} nœud {s.FailureNode})" : "")}, dépassement {s.MaxLimitExcessMeters:F2} m  [{(DateTime.UtcNow - start).TotalSeconds:F0} s]"),
        };
        IterativeLearningResult result = IterativeLearning.Run(stage, in specs, raw, corridor, options);
        if (!result.Valid)
        {
            Console.Error.WriteLine($"Aucun tour valide à la vitesse du solveur après {result.History.Count} tours (arrêt « {result.StopReason} »). Rien d'écrit.");
            ReportCostliest(result.Trajectory, result.Lap, corridor, raw);
            return 1;
        }

        OptimalTrajectory file = result.Trajectory with
        {
            StageId = stageId, VehicleId = vehicleId, SourceHash = OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, stageJson),
            SolverRevision = SolverRevision.Current, TheoreticalLapSeconds = raw.TheoreticalLapSeconds,
            GapToTheoretical = result.Trajectory.LapSeconds / raw.TheoreticalLapSeconds - 1,
            LocalOptimality = new OptimalLocalOptimality(0, TourOptimalScenarios.SegmentMeters, .25f, .01f, 2f, 0d),
        };
        string path = OptimalTrajectoryFile.PathFor(stagesDirectory, stageId, vehicleId);
        OptimalTrajectoryFile.Save(path, file);

        // Le fichier rechargé doit rejouer le même tour, au bit près.
        OptimalTrajectory loaded = OptimalTrajectoryFile.Load(path);
        LapRun replay = TourOptimalScenarios.Replay(loaded, stage, in specs);
        bool same = replay.Seconds == loaded.LapSeconds;
        Console.WriteLine($"Écrit {path} : tour {file.LapSeconds:F3} s pour {file.TheoreticalLapSeconds:F3} s théoriques (écart {file.GapToTheoretical:P2}) ; rejeu {replay.Seconds:R} s, " +
            $"{(same ? "identique" : "DIFFÉRENT")}, valide {replay.Valid}");
        ReportCostliest(file, replay, corridor, raw);
        return same && replay.Valid ? 0 : 1;
    }

    /// <summary>Les 5 tronçons de 200 m où le tour roulé perd le plus de temps sur la vitesse du solveur.</summary>
    private static void ReportCostliest(OptimalTrajectory file, LapRun lap, DrivableCorridor corridor, OptimalTrajectory raw)
    {
        int per = Math.Max(1, (int)(SectionMeters / corridor.SpacingMeters));
        List<(int From, double Lost, double MeanOff)> sections = [];
        for (int from = 0; from < corridor.Count; from += per)
        {
            double lost = 0, off = 0;
            int n = 0;
            for (int i = from; i < Math.Min(corridor.Count, from + per); i++)
            {
                if (lap.Nodes.Visits[i] == 0) continue;
                lost += corridor.SpacingMeters * (1.0 / lap.Nodes.MeanSpeedMps[i] - 1.0 / raw.TargetSpeedMps[i]);
                off = Math.Max(off, lap.Nodes.OffLineMeters[i]);
                n++;
            }
            if (n > 0) sections.Add((from, lost, off));
        }
        Console.WriteLine("  Tronçons les plus coûteux (temps perdu sur la vitesse du solveur, écart de ligne maximal) :");
        foreach ((int from, double lost, double off) in sections.OrderByDescending(s => s.Lost).Take(5))
            Console.WriteLine($"    {from * corridor.SpacingMeters:F0}-{(from + per) * corridor.SpacingMeters:F0} m : {lost:F2} s, {off:F2} m");
    }
}
