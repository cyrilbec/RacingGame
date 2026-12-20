using RacingGame.Harness;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 138, prompt 05 (contrat-rollback.md, sections 4, 5 et 9) : l'ovale, la correction reçue à l'heure (A) ou D pas plus tard (B) donne le même état du
/// solveur au bit près ; une correction hors budget va au présent ; aucune allocation par pas pendant les rollbacks immédiats.
/// </summary>
public sealed class RollbackTests(ITestOutputHelper output)
{
    private void Report(RollbackScenarios.EqualityResult r) =>
        output.WriteLine($"{r.Hz} Hz, D = {r.Depth} : bascule au pas {r.SwitchStep}, égal à la bascule {r.EqualAtSwitch}, {RollbackScenarios.AfterSteps} pas plus tard {r.EqualLater}, "
            + $"premier écart pas {r.FirstDifferentStep} octet {r.FirstDifferentByte} ; immédiats {r.Immediate}, au présent {r.AtPresent}, bascules {r.Switches}");

    [Theory(DisplayName = "rollback immédiat : D = 3, l'état du solveur est celui de la correction à l'heure, à la bascule et 2 000 pas plus tard")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void ImmediateEqualsOnTime(int hz)
    {
        RollbackScenarios.EqualityResult r = RollbackScenarios.Equality(hz, 3);
        Report(r);
        Assert.Equal(1, r.Switches);
        Assert.Equal(1, r.Immediate);
        Assert.Equal(0, r.AtPresent);
        Assert.True(r.EqualAtSwitch, $"états différents à la bascule (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.True(r.EqualLater, $"états différents {RollbackScenarios.AfterSteps} pas plus tard (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.Equal(0, r.FirstDifferentStep);
    }

    [Fact(DisplayName = "rollback : témoin, D = 5 passe au présent et son état diffère de la correction à l'heure")]
    public void BeyondImmediateDiffers()
    {
        RollbackScenarios.EqualityResult r = RollbackScenarios.Equality(1000, 5);
        Report(r);
        Assert.Equal(0, r.Switches);
        Assert.Equal(1, r.AtPresent);
        Assert.False(r.EqualAtSwitch);
    }

    [Fact(DisplayName = "rollback au présent : D = 400 dépasse la profondeur maximale, aucune bascule ni exception")]
    public void DeeperThanBudgetGoesToThePresent()
    {
        RollbackScenarios.PresentResult r = RollbackScenarios.AtPresent(1000, 400);
        output.WriteLine($"D = {r.Depth} : au présent {r.AtPresent}, bascules {r.Switches}, immédiats {r.Immediate}");
        Assert.Equal(1, r.AtPresent);
        Assert.Equal(0, r.Switches);
        Assert.Equal(0, r.Immediate);
    }

    [Fact(DisplayName = "rollback immédiat : 0 octet alloué par pas pendant 20 rollbacks")]
    public void NoAllocationInTheStep()
    {
        RollbackScenarios.AllocationResult r = RollbackScenarios.Allocations(1000);
        output.WriteLine($"{r.Rollbacks} bascules, {r.Steps} pas, {r.Bytes} octet(s) alloué(s)");
        Assert.Equal(20, r.Rollbacks);
        Assert.Equal(0, r.Bytes);
    }
}
