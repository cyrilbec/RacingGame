using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Bench;

/// <summary>Sites porte:Bench de zéro allocation (ControlsCockpitChecks.cs et TerrainWildlifeChecks.cs, plan 127) : lecture de <c>GC.GetAllocatedBytesForCurrentThread</c>.</summary>
[Collection("Allocations")]
public sealed class AllocationsTests
{
    [Fact(DisplayName = "temps réel : zéro allocation du worker FFB")]
    public void RealtimeAllocationScenarios_ForceFeedbackWorker() => Banc.Run(RealtimeAllocationScenarios.ForceFeedbackWorker);

    [Fact(DisplayName = "temps réel : zéro allocation de la boucle sur la minuterie réelle")]
    public void RealtimeAllocationScenarios_RealDeadlineWaiter() => Banc.Run(() => RealtimeAllocationScenarios.RealDeadlineWaiter(TestVehicles.Specs(TestVehicles.ReferenceId)));

    [Fact(DisplayName = "eau sur la piste : coût de Step et zéro allocation")]
    public void CostBench_TrackWater() => Banc.Run(CostBench.TrackWater);
}
