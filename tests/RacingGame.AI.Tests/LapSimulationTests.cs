using RacingGame.Session;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Plan 141, prompt 01 : relais chronométré et modèle des adversaires de <see cref="LapSimulation"/>.</summary>
public sealed class LapSimulationTests
{
    private static AiDriver NewDriver(StageSetup stage, in VehicleSpecs specs) =>
        new(in specs, RacingLine.Constant(new DrivableCorridor(stage), 0), AiDriverScenarios.CapabilityOf(TestVehicles.ReferenceId, in specs), .85f);

    [Theory(DisplayName = "LapSimulation : un relais rend les tours que rend Run, à 0,5 % près")]
    [InlineData(false)]
    [InlineData(true)]
    public void RunStint_matches_Run(bool opponentModel)
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        StageSetup stage = SyntheticStage.Oval();
        LapRunOptions options = new() { OpponentModel = opponentModel };
        LapRun single = LapSimulation.Run(stage, in specs, NewDriver(stage, in specs), 1, options);
        StintRun stint = LapSimulation.RunStint(stage, in specs, NewDriver(stage, in specs), 1, 2, options);
        Assert.True(single.Valid, "Run");
        Assert.False(stint.Lost, stint.LossReason);
        Assert.Equal(2, stint.LapSeconds.Count);
        foreach (double lap in stint.LapSeconds) Assert.InRange(lap, single.Seconds * .995, single.Seconds * 1.005);
    }

    [Fact(DisplayName = "LapSimulation : le modèle des adversaires boucle un tour, sans effet quand il est faux")]
    public void OpponentModel_default_is_unchanged()
    {
        VehicleSpecs specs = TestVehicles.Specs(TestVehicles.ReferenceId);
        StageSetup stage = SyntheticStage.Oval();
        LapRun player = LapSimulation.Run(stage, in specs, NewDriver(stage, in specs), 1);
        LapRun explicitPlayer = LapSimulation.Run(stage, in specs, NewDriver(stage, in specs), 1, new LapRunOptions { OpponentModel = false });
        Assert.Equal(player.Seconds, explicitPlayer.Seconds);
        LapRun opponent = LapSimulation.Run(stage, in specs, NewDriver(stage, in specs), 1, new LapRunOptions { OpponentModel = true });
        Assert.True(opponent.Valid);
        Assert.InRange(opponent.Seconds, player.Seconds * .95, player.Seconds * 1.05);
    }
}
