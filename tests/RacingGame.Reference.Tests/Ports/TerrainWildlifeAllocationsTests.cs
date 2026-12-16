using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/TerrainWildlifeChecks.cs (plan 127).</summary>
[Collection("Allocations")]
public sealed class TerrainWildlifeAllocationsTests
{
    [Fact(DisplayName = "dents : allocation (0 octet par pas)")]
    public void KerbTeethSolverScenarios_Allocation()
    {
        KerbTeethSolverScenarios.Allocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "dalles : allocation du pas (0 octet par pas)")]
    public void SlabJointSolverScenarios_Allocation()
    {
        SlabJointSolverScenarios.Allocation(TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "eau sur la piste : zéro allocation de Step et du passage des roues")]
    public void TrackWaterScenarios_Allocation()
    {
        TrackWaterScenarios.Allocation();
    }

    [Fact(DisplayName = "oiseaux : allocation (20 groupes, 300 oiseaux, 32 voitures : 0 octet par Step + Evaluate)")]
    public void BirdScenarios_Allocation()
    {
        BirdScenarios.Allocation();
    }
}
