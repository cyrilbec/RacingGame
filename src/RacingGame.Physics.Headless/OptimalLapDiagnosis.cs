using System.Globalization;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>--ai-diagnose --vehicle id --stage id</c> : rejoue le meilleur tour d'<see cref="OptimalLapSearch"/> (options par défaut),
/// écrit <c>artifacts/optimal/diagnose-stage-vehicule.csv</c> (une ligne par nœud) et résume où le tour perd du temps face au profil
/// quasi-statique de la même ligne : Σ (temps passé au nœud − Δs / v_qss). Outil de lecture : aucun verdict.
/// </summary>
internal static class OptimalLapDiagnosis
{
    private const float SegmentMeters = 200f;

    private sealed class CommandTap(AiDriver driver) : IDriverCommandSource
    {
        public float Brake { get; private set; }
        public void Reset() => driver.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs command = driver.GetCommand(in step, in observation);
            Brake = command.Brake;
            return command;
        }
    }

    /// <summary>Tour régulier rejoué jusqu'à l'échec : nœuds où le châssis touche un mur (frottement actif) avant la perte.</summary>
    private static void TraceFailure(StageSetup stage, in VehicleSpecs specs, DriverCapability capability, int failureNode)
    {
        OptimalLapOptions options = new();
        DrivableCorridor corridor = new(stage, options.Limits.ToCorridorOptions(in specs, options.Corridor));
        float[] ones = new float[corridor.Count];
        Array.Fill(ones, 1f);
        AiDriver driver = new(in specs, RacingLine.Constant(corridor, 0), capability, options.RegularPace, ones);
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Tires: TireStartConditions.Optimal(in specs, 20f)));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        int lastNode = -1, firstScrape = -1, scrapeNode = -1;
        for (int i = 0; i < (int)(400 * PhysicsSession.ReferenceFrequencyHz); i++)
        {
            PublishedStep step = session.Advance();
            if (driver.ProgressMeters <= 0) continue;
            if (step.Scrape.Active && driver.NodeIndex > 1000 && driver.NodeIndex <= 1110 && i % 40 == 0)
                Console.Error.WriteLine($"  . frottement nœud {driver.NodeIndex} zone {step.Scrape.Zone} force {step.Scrape.NormalForceNewtons:F0} N, vitesse {step.Vehicle.State.LinearVelocityMps.Length():F1}, écart {driver.OffLineMeters:F2}");
            if (step.Scrape.Active && scrapeNode < 0)
            {
                scrapeNode = driver.NodeIndex;
                firstScrape = i;
                Console.Error.WriteLine($"  Contact : premier frottement au nœud {scrapeNode}, zone {step.Scrape.Zone}, vitesse {step.Vehicle.State.LinearVelocityMps.Length():F1} m/s, " +
                    $"écart de ligne {driver.OffLineMeters:F2} m, cap {driver.HeadingErrorRad:F2} rad");
            }
            if (MathF.Abs(driver.HeadingErrorRad) > 1.3f)
            {
                lastNode = driver.NodeIndex;
                Console.Error.WriteLine($"  Tête-à-queue au nœud {lastNode} (écart de ligne {driver.OffLineMeters:F2} m, vitesse {step.Vehicle.State.LinearVelocityMps.Length():F1} m/s, " +
                    $"{(scrapeNode >= 0 ? $"{(i - firstScrape) / (double)PhysicsSession.ReferenceFrequencyHz:F2} s après le premier contact" : "aucun contact avant")})");
                break;
            }
        }
        Console.Error.WriteLine($"  Échec de la recherche au nœud {failureNode} ; rejeu du tour régulier : perte au nœud {lastNode}, premier contact au nœud {scrapeNode}.");
    }

    public static int Run(string vehicleId, VehicleSpecs specs, string stageId, StageSetup stage)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability);
        Console.WriteLine($"Recherche : {result.LapSeconds:F3} s (régulier {result.RegularSeconds:F3} s, quasi-statique {result.QuasiStaticSeconds:F3} s, " +
            $"{result.Iterations} itérations, {result.Evaluations} tours, {result.ElapsedSeconds:F0} s, arrêt « {result.StopReason} »)");
        if (!result.Valid)
        {
            LapRun lap = result.Lap;
            Console.Error.WriteLine($"Aucun tour valide : fini {lap.Finished}, limites respectées {lap.LimitsRespected} (excès maximal {lap.MaxLimitExcessMeters:F2} m), " +
                $"échec « {lap.FailureReason} » au nœud {lap.FailureNode}, écart de ligne maximal {lap.MaxOffLineMeters:F2} m. Pas de diagnostic.");
            foreach (OptimalLapStep h in result.History)
                Console.Error.WriteLine($"    {h.Iteration,2} {h.Kind,-10} {h.Seconds,8:F2} s valide {h.Valid}");
            TraceFailure(stage, in specs, capability, lap.FailureNode);
            return 1;
        }

        AiDriver driver = result.CreateDriver(stage, in specs);
        RacingLine line = driver.Line;
        DrivableCorridor corridor = line.Corridor;
        int count = corridor.Count;
        float spacing = corridor.SpacingMeters;
        float[] qss = SpeedProfile.Compute(line, capability, 1f);
        CommandTap tap = new(driver);

        int[] visits = new int[count];
        double[] speed = new double[count], target = new double[count], offLine = new double[count], gripF = new double[count], gripR = new double[count],
            tempF = new double[count], tempR = new double[count], throttle = new double[count], brake = new double[count], steer = new double[count];
        double dt = 1d / PhysicsSession.ReferenceFrequencyHz;

        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, tap, stage.Course, stage.Terrain);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        StageTiming timing = new(stage.Course);
        bool loop = corridor.IsLoop, armed = !loop;
        int warm = loop ? result.WarmupLaps : 0;
        if (armed) timing.Reset(new StageSample(spawn.PositionMeters, 0d));
        double seconds = 0;
        long windowSteps = 0, inWindowF = 0, inWindowR = 0;
        bool finished = false;
        int limit = (int)(600 * PhysicsSession.ReferenceFrequencyHz);
        for (int steps = 0; steps < limit; steps++)
        {
            PublishedStep step = session.Advance();
            Vector3 position = step.Vehicle.State.PositionMeters;
            if (!armed && driver.LoopsCompleted == warm && driver.NodeIndex >= count - 8)
            {
                timing.Reset(new StageSample(position, step.SimulationTimeSeconds));
                armed = true;
            }
            if (!armed) continue;
            StageStatus status = timing.Advance(new StageSample(position, step.SimulationTimeSeconds));
            if (status.IsRunning)
            {
                int n = driver.NodeIndex;
                visits[n]++;
                speed[n] += step.Vehicle.State.LinearVelocityMps.Length();
                target[n] += driver.TargetSpeedMps;
                offLine[n] += MathF.Abs(driver.OffLineMeters);
                throttle[n] += step.Throttle01;
                brake[n] += tap.Brake;
                steer[n] += MathF.Abs(step.SteeringWheelAngleRad);
                if (step.Telemetry is { } w)
                {
                    gripF[n] += MathF.Max(w.FrontLeft.GripUtilization, w.FrontRight.GripUtilization);
                    gripR[n] += MathF.Max(w.RearLeft.GripUtilization, w.RearRight.GripUtilization);
                }
                if (step.Vehicle.Presentation.TireTemperatureC is Vector4 t)
                {
                    tempF[n] += (t.X + t.Y) * .5f;
                    tempR[n] += (t.Z + t.W) * .5f;
                    if (step.Vehicle.Presentation.TireOptimalTemperatureC is Vector4 w4)
                    {
                        windowSteps++;
                        if (t.X >= w4.X && t.X <= w4.Y && t.Y >= w4.X && t.Y <= w4.Y) inWindowF++;
                        if (t.Z >= w4.Z && t.Z <= w4.W && t.W >= w4.Z && t.W <= w4.W) inWindowR++;
                    }
                }
            }
            if (status.IsFinished)
            {
                finished = status.CheckpointsPassed == status.CheckpointCount;
                seconds = status.ElapsedSeconds;
                break;
            }
        }
        if (!finished)
        {
            Console.Error.WriteLine("Le rejeu n'a pas fini son tour.");
            return 1;
        }

        // Classe des nœuds : freinage, appui (en virage sans gaz), sortie (en virage, gaz), ligne droite.
        string[] kind = new string[count];
        double[] lost = new double[count];
        double Mean(double[] a, int i) => visits[i] > 0 ? a[i] / visits[i] : 0;
        for (int i = 0; i < count; i++)
        {
            double nodeTime = visits[i] * dt;
            lost[i] = visits[i] > 0 ? nodeTime - spacing / qss[i] : 0;
            float demand = MathF.Abs(line.Curvature[i]) * qss[i] * qss[i];
            kind[i] = Mean(brake, i) > .15 ? "freinage" : demand > 3f ? (Mean(throttle, i) > .5 ? "sortie" : "appui") : "droite";
        }
        // Sommets : minima locaux du profil quasi-statique en virage (±10 nœuds).
        List<int> apexes = [];
        for (int i = 0; i < count; i++)
        {
            if (MathF.Abs(line.Curvature[i]) * qss[i] * qss[i] <= 3f) continue;
            bool minimum = true;
            for (int k = -10; k <= 10 && minimum; k++) if (qss[corridor.Index(i + k)] < qss[i]) minimum = false;
            if (minimum) apexes.Add(i);
        }

        string directory = Path.GetFullPath(Path.Combine("artifacts", "optimal"));
        Directory.CreateDirectory(directory);
        string csv = Path.Combine(directory, $"diagnose-{stageId}-{vehicleId}.csv");
        CultureInfo c = CultureInfo.InvariantCulture;
        using (StreamWriter writer = new(csv))
        {
            writer.WriteLine("node,station_m,class,speed_mps,target_mps,qss_mps,offline_m,grip_front,grip_rear,tire_front_c,tire_rear_c,throttle,brake,steer_rad,lost_s");
            for (int i = 0; i < count; i++)
            {
                double v = visits[i] > 0 ? spacing / (visits[i] * dt) : 0;
                writer.WriteLine(string.Join(',', [i.ToString(c), (i * spacing).ToString("F1", c), kind[i], v.ToString("F2", c), Mean(target, i).ToString("F2", c),
                    qss[i].ToString("F2", c), Mean(offLine, i).ToString("F2", c), Mean(gripF, i).ToString("F3", c), Mean(gripR, i).ToString("F3", c),
                    Mean(tempF, i).ToString("F1", c), Mean(tempR, i).ToString("F1", c), Mean(throttle, i).ToString("F3", c), Mean(brake, i).ToString("F3", c),
                    Mean(steer, i).ToString("F4", c), lost[i].ToString("F4", c)]));
            }
        }

        double total = lost.Sum();
        Console.WriteLine($"Diagnostic {vehicleId} / {stageId} : tour rejoué {seconds:F3} s, quasi-statique de la même ligne {result.QuasiStaticSeconds:F3} s, " +
            $"écart {seconds - result.QuasiStaticSeconds:F3} s (Σ pertes par nœud {total:F3} s). CSV : {csv}");
        int perSegment = Math.Max(1, (int)(SegmentMeters / spacing));
        List<(int From, double Lost)> segments = [];
        for (int s = 0; s < count; s += perSegment)
            segments.Add((s, Enumerable.Range(s, Math.Min(perSegment, count - s)).Sum(i => lost[i])));
        Console.WriteLine("  Tronçons les plus coûteux (200 m) :");
        foreach ((int from, double l) in segments.OrderByDescending(x => x.Lost).Take(8))
            Console.WriteLine($"    {from * spacing,6:F0}-{Math.Min(count, from + perSegment) * spacing,6:F0} m : {l:F2} s ({l / total:P0}), classe dominante {Dominant(from, perSegment)}");
        string Dominant(int from, int length) => Enumerable.Range(from, Math.Min(length, count - from)).GroupBy(i => kind[i])
            .OrderByDescending(g => g.Sum(i => lost[i])).First().Key;
        Console.Write("  Répartition des pertes :");
        foreach (string k in new[] { "freinage", "appui", "sortie", "droite" })
            Console.Write($" {k} {Enumerable.Range(0, count).Where(i => kind[i] == k).Sum(i => lost[i]) / total:P0} ({Enumerable.Range(0, count).Count(i => kind[i] == k) * spacing:F0} m)");
        Console.WriteLine();
        double tireF = Enumerable.Range(0, count).Where(i => visits[i] > 0).Average(i => Mean(tempF, i));
        double tireR = Enumerable.Range(0, count).Where(i => visits[i] > 0).Average(i => Mean(tempR, i));
        Console.WriteLine($"  Pneus : {tireF:F0} °C avant, {tireR:F0} °C arrière en moyenne (maxima {result.MaxFrontTireC:F0}/{result.MaxRearTireC:F0})" +
            (windowSteps > 0 ? $" ; part du tour dans la plage optimale : avant {(double)inWindowF / windowSteps:P0}, arrière {(double)inWindowR / windowSteps:P0}" : " ; plage optimale indisponible"));
        if (apexes.Count > 0)
            Console.WriteLine($"  Sommets ({apexes.Count}) : adhérence avant {apexes.Average(i => Mean(gripF, i)):F2}, arrière {apexes.Average(i => Mean(gripR, i)):F2}, " +
                $"vitesse réelle/quasi-statique {apexes.Average(i => spacing / (visits[i] * dt) / qss[i]):P0}");
        Console.WriteLine($"  Ligne : écart moyen {Enumerable.Range(0, count).Where(i => visits[i] > 0).Average(i => Mean(offLine, i)):F2} m, maximal {result.MaxOffLineMeters:F2} m ; " +
            $"vitesse réelle/cible {Enumerable.Range(0, count).Where(i => visits[i] > 0 && target[i] > 0).Average(i => spacing / (visits[i] * dt) / Mean(target, i)):P0}");
        return 0;
    }
}
