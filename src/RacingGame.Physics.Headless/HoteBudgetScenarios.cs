using System.Diagnostics;
using static RacingGame.Harness.FrontiereClientScenarios;
using System.Globalization;
using RacingGame.Host;
using RacingGame.Host.Features;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Banc « hôte : coût par module » (plan 118) : séquence de « hôte : vue rejouée identique » avec <c>MeasureFeatures</c> ; moyenne et p99 de chaque
/// module, part moyenne du Tick. Budgets de <see cref="HostFeatureEntry"/> : absolu = 2 × p99 arrondi aux 5 µs supérieurs (au moins 5),
/// relatif = 2 × part moyenne arrondie au pour cent supérieur. Dépassement : AVERT, sans échec. Deux passages, le plus bas retenu.
/// </summary>
internal static class HoteBudgetScenarios
{
    internal sealed record Cost(string Name, double MeanMicros, double P99Micros, double Share);

    public static void Bench()
    {
        List<Cost> best = [];
        for (int pass = 0; pass < 2; pass++)
        {
            List<Cost> run = FrontiereClientHote.PlayHoteBudget();
            if (best.Count == 0) best = run;
            else best = [.. best.Select((c, i) => run[i].P99Micros < c.P99Micros ? run[i] : c)];
        }
        List<string> warnings = [];
        Console.WriteLine("  module µs-moyen µs-p99 part budget-µs budget-% proposé-µs proposé-%");
        foreach (Cost cost in best)
        {
            HostFeatureEntry entry = HostFeatures.All.First(e => e.Name == cost.Name);
            double proposedMicros = Math.Max(5, Math.Ceiling(2 * cost.P99Micros / 5) * 5);
            double proposedShare = Math.Ceiling(2 * cost.Share * 100) / 100;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  {cost.Name} {cost.MeanMicros:F2} {cost.P99Micros:F2} {cost.Share:P1} {entry.BudgetMicroseconds:F0} {entry.BudgetShare * 100:F0} {proposedMicros:F0} {proposedShare * 100:F0}"));
            if (cost.P99Micros > entry.BudgetMicroseconds)
                warnings.Add(string.Create(CultureInfo.InvariantCulture, $"AVERT hôte : {cost.Name} {cost.P99Micros:F1} > {entry.BudgetMicroseconds:F0}"));
            if (cost.Share > entry.BudgetShare)
                warnings.Add(string.Create(CultureInfo.InvariantCulture, $"AVERT hôte : {cost.Name} part {cost.Share * 100:F1} % > {entry.BudgetShare * 100:F0} %"));
        }
        if (warnings.Count > 0) throw new BenchThresholdException(string.Join(" ; ", warnings));
    }
}

internal static partial class FrontiereClientHote
{
    /// <summary>Séquence de référence avec <c>MeasureFeatures</c> : coût par module (µs) sur les images 30 à 599 ; échoue si le Tick alloue.</summary>
    internal static List<HoteBudgetScenarios.Cost> PlayHoteBudget()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-hote-budget-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            HostOptions options = RainOptions(clientRoot, userData, pace, [VehicleId, VehicleId], HostBirdDensity.Normal) with { MeasureFeatures = true };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            RainSetup(host);
            ProbeClient client = new(host.Info);
            using SteppedHost running = pace.Start(host);
            int count = host.Features.Count;
            List<double>[] samples = [.. Enumerable.Range(0, count).Select(_ => new List<double>(HoteReferenceScenarios.Frames))];
            List<double> totals = new(HoteReferenceScenarios.Frames);
            long bytes = 0;
            FrameView view = default;
            for (int i = 0; i < HoteReferenceScenarios.Frames; i++)
            {
                if (i == HoteReferenceScenarios.ResetFrame) host.Commands.Send(HostAction.ResetAttempt);
                host.UpdateControls(Frame);
                long a1 = GC.GetAllocatedBytesForCurrentThread();
                long t0 = HoteReferenceBench.Now();
                host.Tick(Frame, ref view);
                long t1 = HoteReferenceBench.Now();
                long a2 = GC.GetAllocatedBytesForCurrentThread();
                client.Apply(in view, host.Buffers, host.Events);
                if (i >= 30)
                {
                    bytes += a2 - a1;
                    totals.Add(HoteReferenceBench.Micros(0, t1 - t0));
                    for (int f = 0; f < count; f++) samples[f].Add(HoteReferenceBench.Micros(0, host.FeatureTicks[f]));
                }
                pace.Advance(Frame);
            }
            if (bytes != 0) throw new InvalidOperationException($"Tick avec MeasureFeatures : {bytes} octets alloués sur {totals.Count} images, attendu 0");
            double totalMean = totals.Average();
            List<HoteBudgetScenarios.Cost> costs = [];
            for (int f = 0; f < count; f++)
            {
                double[] sorted = [.. samples[f].Order()];
                double mean = sorted.Average();
                costs.Add(new(host.Features[f].Name, mean, sorted[(int)Math.Ceiling(sorted.Length * .99) - 1], mean / totalMean));
            }
            return costs;
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

internal static class HoteReferenceBench
{
    public static long Now() => Stopwatch.GetTimestamp();

    public static double Micros(long from, long to) => (to - from) * 1e6 / Stopwatch.Frequency;
}
