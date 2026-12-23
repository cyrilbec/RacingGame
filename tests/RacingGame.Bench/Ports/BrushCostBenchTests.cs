using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Coût du pneu à brosses : information seulement (aucun seuil), à comparer en alternant avant et après.</summary>
[Collection("Horloge")]
public sealed class BrushCostBenchTests
{
    public static IEnumerable<TheoryDataRow<string, int>> Cas() =>
        new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup", TestVehicles.SecondId, "indycar_2026_road" }
            .Select(vehicle => new TheoryDataRow<string, int>(vehicle, 32) { TestDisplayName = $"coût de la brosse, 32 éléments, {vehicle}" })
            .Append(new TheoryDataRow<string, int>(TestVehicles.ReferenceId, 10) { TestDisplayName = "coût de la brosse, 10 éléments, adversaire GT3 R" });

    [Theory]
    [MemberData(nameof(Cas))]
    public void BrushCostBench_Run(string vehicle, int elements) => Banc.Run(() => BrushCostBench.Run(vehicle, TestVehicles.Specs(vehicle), elements));
}
