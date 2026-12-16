using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench portés de Registres/TerrainWildlifeChecks.cs (plan 127). Le zéro allocation de l'eau est dans <see cref="AllocationsTests"/>.</summary>
[Collection("Horloge")]
public sealed class TerrainWildlifeTests
{
    [Fact(DisplayName = "aérodynamique : sillage, coût de ComputeWakes avec 32 voitures (AVERT au-delà de 10 µs par pas)")]
    public void AeroWakeCostBench_ComputeCost() => Banc.Run(() => AeroWakeCostBench.ComputeCost(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "hôte : coût par module (séquence de référence, p99 et part du Tick par module ; AVERT au-delà du budget de HostFeatureEntry)")]
    public void HoteBudgetScenarios_Bench() => Banc.Run(HoteBudgetScenarios.Bench);

    [Fact(DisplayName = "oiseaux : coût par image (1 Step + 1 Evaluate, AVERT au-delà de 0,2 ms)")]
    public void BirdBench_Cost() => Banc.Run(BirdBench.Cost);
}
