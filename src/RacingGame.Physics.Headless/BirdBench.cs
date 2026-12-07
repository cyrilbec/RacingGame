using System.Diagnostics;
using RacingGame.Host.Wildlife;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Banc du coût des oiseaux (plan 64) : hors du type bloquant <see cref="BirdScenarios"/> car il lit l'horloge.</summary>
internal static class BirdBench
{
    /// <summary>Banc : 1 pas + 1 évaluation par image, 300 oiseaux, 32 voitures ; AVERT au-delà de 0,2 ms.</summary>
    public static void Cost()
    {
        (BirdWorld world, BirdScenarios.CarAt car, BirdPose[] poses) = BirdScenarios.Crowd();
        WildlifeTrafficSample sample = default;
        int tick = 0, shown = 0;
        double Window(int images)
        {
            long start = Stopwatch.GetTimestamp();
            for (int k = 0; k < images; k++, tick++)
            {
                BirdScenarios.StepOnce(world, ref sample, tick, 32, car, 0f, default);
                shown += world.Evaluate(tick * BirdScenarios.Dt, BirdScenarios.Viewer, poses);
            }
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds / images;
        }
        Window(2000);
        double best = double.MaxValue;
        for (int w = 0; w < 5; w++) best = Math.Min(best, Window(4000));
        Console.WriteLine($"  ~ oiseaux : {best * 1000:F1} µs par image (1 Step + 1 Evaluate, 300 oiseaux, 32 voitures)");
        BirdScenarios.Require(shown > 0, "aucune pose produite");
        if (best > .2) throw new BenchThresholdException($"coût {best:F3} ms par image au-delà de 0,2 ms");
    }
}
