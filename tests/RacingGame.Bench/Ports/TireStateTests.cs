using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/TireStateChecks.cs (plan 127).</summary>
[Collection("Horloge")]
public sealed class TireStateTests
{
    public static IEnumerable<TheoryDataRow<string, int>> CoutParVoiture() =>
        new[] { TestVehicles.ReferenceId, "porsche_992_gt3_cup", TestVehicles.SecondId, "indycar_2026_road" }
            .SelectMany(vehicle => new[] { 1000, 2000 }.Select(hz => new TheoryDataRow<string, int>(vehicle, hz)
            {
                TestDisplayName = $"coût du pas par voiture : moyenne et 99e centile, {vehicle}, {hz} Hz",
            }));

    [Theory]
    [MemberData(nameof(CoutParVoiture))]
    public void CostBench_StepCostPerCar(string vehicle, int hz) => Banc.Run(() => CostBench.StepCostPerCar(TestVehicles.Specs(vehicle), hz));

    [Fact(DisplayName = "émissions : coût à 4 000 Hz (Porsche 992)")]
    public void CostBench_Emissions() => Banc.Run(() => CostBench.Emissions(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "plats de pneu : coût par pas à 4 000 Hz (Porsche 992)")]
    public void CostBench_FlatSpot() => Banc.Run(() => CostBench.FlatSpot(TestVehicles.Specs(TestVehicles.ReferenceId)));
}
