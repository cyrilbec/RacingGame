using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>Builds a deterministic end-of-weekend rubber baseline from one AI lap's unsaturated deposits.</summary>
internal static class RubberBaselineTool
{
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
        LapRun run = RubberBaselineLap.BaselineLap(stage, in specs, state);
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
