using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Builds a deterministic end-of-weekend rubber baseline from one AI lap's unsaturated deposits.</summary>
internal static class RubberBaselineTool
{
    public static void VerifySebringMap(StageSetup stage, in VehicleSpecs specs)
    {
        RubberGrid map = stage.RubberBaseline ?? throw new InvalidDataException("Carte de gomme absente du stage.");
        double rubberOnLine = 0, rubberFourMeters = 0;
        int samples = 0;
        TrackRubberState probe = new(stage.Course.Road, new RubberGrid(map.LengthMeters, map.HalfWidthMeters), new());
        probe.DepositObserved = (station, offset, power, direction, dt) =>
        {
            map.Sample(station, offset, out float line, out _);
            map.Sample(station, offset + 4, out float left, out _);
            map.Sample(station, offset - 4, out float right, out _);
            rubberOnLine += line;
            rubberFourMeters += Math.Max(left, right);
            samples++;
        };
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0);
        DriverCapability capability = AiDriverScenarios.CapabilityOf("rubber-baseline", in specs);
        // À RECALIBRER : allure .85 (tour d'Imola) ramenée à .7 sur Sebring (tour invalide à .85 et .8 : sortie en tête-à-queue).
        AiDriver driver = new(in specs, line, capability, .7f);
        LapRun lap = LapSimulation.Run(stage, in specs, driver, corridor.IsLoop ? 1 : 0, rubber: probe);
        if (!lap.Valid || samples == 0) throw new InvalidOperationException($"Tour IA de vérification de la carte invalide (fini {lap.Finished}, portes {lap.GatesInOrder}, limites {lap.LimitsRespected}, excès {lap.MaxLimitExcessMeters:F2} m, échec {lap.FailureReason ?? "aucun"} au nœud {lap.FailureNode}, échantillons {samples}).");

        float CurvatureAt(float station)
        {
            float length = stage.Course.Road.Length;
            var before = stage.Course.Road.At((station - 5f + length) % length).Forward;
            var after = stage.Course.Road.At((station + 5f) % length).Forward;
            return MathF.Atan2(before.X * after.Y - before.Y * after.X,
                before.X * after.X + before.Y * after.Y) / 10f;
        }
        List<(float Curvature, float Station)> corners = stage.Course.Road.Frames
            .Select(frame => (CurvatureAt(frame.Station), frame.Station))
            .Where(item => MathF.Abs(item.Item1) > .005f)
            .OrderByDescending(item => MathF.Abs(item.Item1)).ToList();
        List<(float Curvature, float Station)> tight = [];
        foreach (var corner in corners)
            if (tight.All(other => MathF.Abs(other.Station - corner.Station) > 100f)) tight.Add(corner);
        double outside = 0, inside = 0; int count = Math.Min(5, tight.Count);
        foreach (var corner in tight.Take(count))
        {
            float direction = MathF.Sign(corner.Curvature);
            // Integrate each side over the corner so a single unrolled cell cannot decide the result.
            for (float along = -25f; along <= 25f; along += RubberGrid.StationCellMeters)
            {
                for (float across = RubberGrid.LateralCellMeters; across <= map.HalfWidthMeters; across += RubberGrid.LateralCellMeters)
                {
                    map.Sample(corner.Station + along, -direction * across, out _, out float outerMarbles);
                    map.Sample(corner.Station + along, direction * across, out _, out float innerMarbles);
                    outside += outerMarbles;
                    inside += innerMarbles;
                }
            }
        }
        Console.WriteLine($"  carte Sebring : gomme sous les roues {rubberOnLine / samples:F3}, à 4 m {rubberFourMeters / samples:F3}, billes extérieur/intérieur {outside / Math.Max(inside, 1e-6):F2}");
        if (rubberOnLine / samples <= .6 || rubberFourMeters / samples >= .2 ||
            count < 5 || outside <= 2 * Math.Max(inside, 1e-6))
            throw new InvalidOperationException($"Carte Sebring : gomme contacts IA {rubberOnLine / samples:F3}, à 4 m {rubberFourMeters / samples:F3}, rapport billes extérieur/intérieur {outside / Math.Max(inside, 1e-6):F2} sur {count} virages.");
    }

    /// <summary>
    /// The reference lap of the baseline: the regular driver on the road axis at pace .85. The axis of an imported circuit can
    /// pass close to a wall, and the driver tracks its line to within a few decimetres in a bend: the line is kept a car half
    /// width plus that tracking error away from the corridor limits.
    /// </summary>
    internal static LapRun BaselineLap(StageSetup stage, in VehicleSpecs specs, TrackRubberState? rubber)
    {
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0, TrackLimitsExtensions.CarHalfWidthMeters(in specs) + TrackingAllowanceMeters);
        DriverCapability capability = AiDriverScenarios.CapabilityOf("rubber-baseline", in specs);
        AiDriver driver = new(in specs, line, capability, .85f);
        return LapSimulation.Run(stage, in specs, driver, corridor.IsLoop ? 1 : 0, rubber: rubber);
    }

    /// <summary>Room left beside the line for the tracking error of the driver in a bend (measured up to 1.6 m at pace .85).</summary>
    private const float TrackingAllowanceMeters = .8f;

    /// <summary>
    /// The axis of an imported circuit (Sebring) passes 1.5 m from a wall and the driver tracks its line 0.5 m wide
    /// in a bend: the car centre came within 1 m of the wall, the baseline lap hit it and spun. The flat oval has no such
    /// tracking error, so the wall stands 1 m from the axis (the car half width): a wall that close on the right of the
    /// axis, from the first straight through the bends, must not stop the baseline lap.
    /// </summary>
    public static void VerifyWallClearance(in VehicleSpecs specs)
    {
        StageSetup oval = SyntheticStage.Build(
            [SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI),
             SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI)],
            loop: true, SurfaceMaterialId.Asphalt, wall: new SyntheticStage.Wall(150f, 1100f, 1f));
        LapRun lap = BaselineLap(oval, in specs, null);
        Console.WriteLine($"  tour de référence près d'un mur : {(lap.Valid ? "valide" : $"perdu ({lap.FailureReason ?? "portes ou limites"}, noeud {lap.FailureNode})")}");
        if (!lap.Valid)
            throw new InvalidOperationException($"Mur à 1 m de l'axe : le tour de référence de la carte de gomme est perdu ({lap.FailureReason ?? "portes ou limites"}, noeud {lap.FailureNode}).");
    }

    public static int Build(StageSetup stage, in VehicleSpecs specs, string stageJsonPath, int carLaps = 600,
        float spread = .35f, int seed = 1)
    {
        if (carLaps < 1 || !float.IsFinite(spread) || spread < 0) throw new ArgumentOutOfRangeException(nameof(carLaps));
        const float halfWidth = 12f;
        RubberGrid initial = new(stage.Course.Road.Length, halfWidth);
        TrackRubberState state = new(stage.Course.Road, initial,
            new RubberSettings { DepositPerJoule = 1, MarblesPerJoule = 1, PublishIntervalSeconds = 1000,
                Asphalt = new(0, 0, 0), Curb = new(0, 0, 0) });
        double[] rubberLap = new double[initial.Rubber.Length], marblesLap = new double[initial.Marbles.Length];
        state.DepositObserved = (station, offset, power, direction, dt) =>
        {
            if (!initial.Layout.TryLocate(station, offset, out int row, out _, out _, out _) || power <= 0) return;
            int start = row * initial.LateralCells;
            float dx = initial.LateralCells > 1 ? 2 * halfWidth / (initial.LateralCells - 1) : 1;
            float energy = power * dt;
            float marblesEnergy = MathF.Max(0, power - 15_000) * dt;
            float thrown = offset + MathF.Sign(direction) * 1.2f;
            // Match the solver's .3 m contact and .8 m throw footprints before
            // lateral spreading; otherwise calibration concentrates energy in one cell.
            for (int lateral = 0; lateral < initial.LateralCells; lateral++)
            {
                float position = -halfWidth + lateral * dx;
                if (MathF.Abs(position - offset) <= MathF.Max(.15f, dx * .5f))
                    rubberLap[start + lateral] += energy;
                if (thrown >= -halfWidth && thrown <= halfWidth && MathF.Abs(position - thrown) <= .4f)
                    marblesLap[start + lateral] += marblesEnergy;
            }
        };
        LapRun run = BaselineLap(stage, in specs, state);
        if (!run.Valid) throw new InvalidOperationException($"Tour IA invalide : {run.FailureReason ?? "portes ou limites"}.");

        double[] rubberAll = new double[rubberLap.Length], marblesAll = new double[marblesLap.Length];
        Random random = new(seed);
        double rho = Math.Exp(-50d / 50d), innovation = Math.Sqrt(1 - rho * rho);
        for (int car = 0; car < carLaps; car++)
        {
            double shift = Gaussian(random) * spread;
            int stride = Math.Max(1, (int)Math.Round(50 / (double)initial.Layout.StationCellMeters));
            double[] shifts = new double[(initial.StationCells + stride - 1) / stride + 1];
            shifts[0] = shift;
            for (int i = 1; i < shifts.Length; i++) shifts[i] = rho * shifts[i - 1] + innovation * spread * Gaussian(random);
            for (int index = 0; index < rubberLap.Length; index++)
            {
                if (rubberLap[index] == 0 && marblesLap[index] == 0) continue;
                int s = index / initial.LateralCells, l = index % initial.LateralCells;
                int segment = s / stride; double fraction = (s % stride) / (double)stride;
                int offsetCells = (int)Math.Round((shifts[segment] * (1 - fraction) + shifts[Math.Min(segment + 1, shifts.Length - 1)] * fraction) / initial.Layout.LateralCellMeters);
                int target = l + offsetCells; if ((uint)target >= (uint)initial.LateralCells) continue;
                int dest = s * initial.LateralCells + target;
                rubberAll[dest] += rubberLap[index]; marblesAll[dest] += marblesLap[index];
            }
        }
        double p95Rubber = Percentile(rubberLap, .95), p95Marbles = Percentile(marblesLap, .95);
        double mapP95Rubber = Percentile(rubberAll, .95), mapP95Marbles = Percentile(marblesAll, .95);
        if (p95Rubber <= 0 || p95Marbles <= 0 || mapP95Rubber <= 0 || mapP95Marbles <= 0)
            throw new InvalidOperationException("Le tour IA n'a pas produit assez d'énergie pour calibrer les deux cartes.");
        double scaleRubber = carLaps * p95Rubber, scaleMarbles = carLaps * p95Marbles / .6;
        for (int i = 0; i < initial.Rubber.Length; i++)
        {
            // Model diminishing buildup on cells that already carry rubber, with full coverage at p95.
            initial.Rubber[i] = (float)Math.Sqrt(Math.Clamp(rubberAll[i] / mapP95Rubber, 0, 1));
            initial.Marbles[i] = (float)Math.Clamp(.6 * marblesAll[i] / mapP95Marbles, 0, 1);
        }
        string mapPath = Path.Combine(Path.GetDirectoryName(stageJsonPath)!, "rubber.bin");
        using (FileStream output = File.Create(mapPath)) initial.Write(output);
        JsonObject root = JsonNode.Parse(File.ReadAllText(stageJsonPath))!.AsObject();
        JsonObject rubber = root["rubber"] as JsonObject ?? new JsonObject();
        rubber["map"] = "rubber.bin"; rubber["halfWidthMeters"] = halfWidth;
        rubber["depositPerJoule"] = (float)(1 / scaleRubber); rubber["marblesPerJoule"] = (float)(1 / scaleMarbles);
        root["rubber"] = rubber;
        File.WriteAllText(stageJsonPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
        Console.WriteLine($"grille {initial.StationCells}x{initial.LateralCells}; gomme p50/p95 {Percentile(initial.Rubber.ToArray(), .5):F3}/{Percentile(initial.Rubber.ToArray(), .95):F3}; billes p50/p95 {Percentile(initial.Marbles.ToArray(), .5):F3}/{Percentile(initial.Marbles.ToArray(), .95):F3}; depositPerJoule={(float)(1 / scaleRubber):G8}; marblesPerJoule={(float)(1 / scaleMarbles):G8}");
        return 0;
    }

    private static double Percentile(double[] values, double percentile)
    { double[] sorted = values.Where(value => double.IsFinite(value) && value > 0).Order().ToArray(); return sorted.Length == 0 ? 0 : sorted[(int)Math.Clamp(Math.Ceiling(percentile * sorted.Length) - 1, 0, sorted.Length - 1)]; }
    private static double Percentile(float[] values, double percentile) => Percentile(values.Select(value => (double)value).ToArray(), percentile);
    private static double Gaussian(Random random) { double u1 = 1 - random.NextDouble(), u2 = 1 - random.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
}
