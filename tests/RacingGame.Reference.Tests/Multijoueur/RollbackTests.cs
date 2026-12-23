using RacingGame.Harness;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 138, prompts 05 et 06 (contrat-rollback.md, sections 4, 5 et 9) : l'ovale, la correction reçue à l'heure (A) ou D pas plus tard (B) donne le même état du
/// solveur au bit près, en immédiat comme étalé sur le thread de travail ; une correction hors budget va au présent ; aucune allocation par pas pendant les rollbacks.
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

    private void Report(RollbackSpreadScenarios.SpreadResult r) =>
        output.WriteLine($"{r.Hz} Hz, D = {r.Depth} : bascule au pas {r.SwitchStep} (k = {r.Lag} pas), égal à la bascule {r.EqualAtSwitch}, {RollbackScenarios.AfterSteps} pas plus tard "
            + $"{r.EqualLater}, premier écart pas {r.FirstDifferentStep} octet {r.FirstDifferentByte} ; étalés {r.Spread}, relances {r.Restarts}, au présent {r.AtPresent}, "
            + $"immédiats {r.Immediate}, bascules {r.Switches}");

    [Theory(DisplayName = "rollback étalé : l'état du solveur est celui de la correction à l'heure, à la bascule et 2 000 pas plus tard")]
    [InlineData(1000, 5)]
    [InlineData(1000, 200)]
    [InlineData(2000, 200)]
    [InlineData(2000, 400)]
    public void SpreadEqualsOnTime(int hz, int depth)
    {
        RollbackSpreadScenarios.SpreadResult r = RollbackSpreadScenarios.Equality(hz, depth);
        Report(r);
        Assert.NotEqual(0, r.SwitchStep);
        Assert.Equal(1, r.Spread);
        Assert.Equal(1, r.Switches);
        Assert.Equal(0, r.Immediate);
        Assert.Equal(0, r.AtPresent);
        Assert.Equal(0, r.Restarts);
        Assert.True(r.EqualAtSwitch, $"états différents à la bascule (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.True(r.EqualLater, $"états différents {RollbackScenarios.AfterSteps} pas plus tard (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.Equal(0, r.FirstDifferentStep);
    }

    [Theory(DisplayName = "rollback étalé : une seconde correction plus ancienne que le départ relance le travail, même état final")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void SecondOlderCorrectionRestarts(int hz)
    {
        RollbackSpreadScenarios.SpreadResult r = RollbackSpreadScenarios.Restart(hz, 200);
        Report(r);
        Assert.NotEqual(0, r.SwitchStep);
        Assert.Equal(1, r.Restarts);
        Assert.Equal(1, r.Switches);
        Assert.Equal(0, r.AtPresent);
        Assert.True(r.EqualAtSwitch, $"états différents à la bascule (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.True(r.EqualLater, $"états différents {RollbackScenarios.AfterSteps} pas plus tard (premier écart : pas {r.FirstDifferentStep}, octet {r.FirstDifferentByte})");
        Assert.Equal(0, r.FirstDifferentStep);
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

    [Fact(DisplayName = "rollback étalé : 0 octet alloué par pas pendant 20 rollbacks sur le thread de simulation")]
    public void NoAllocationInTheSpreadStep()
    {
        RollbackSpreadScenarios.SpreadAllocationResult r = RollbackSpreadScenarios.Allocations(1000);
        output.WriteLine($"{r.Rollbacks} bascules ({r.SpreadSwitches} étalées), {r.Steps} pas, {r.Bytes} octet(s) alloué(s)");
        Assert.Equal(20, r.Rollbacks);
        Assert.Equal(20, r.SpreadSwitches);
        Assert.Equal(0, r.Bytes);
    }

    [Fact(DisplayName = "rollback étalé : le thread de travail s'arrête au Dispose, même en plein travail")]
    public void WorkerStopsOnDispose()
    {
        RollbackSpreadScenarios.StopResult r = RollbackSpreadScenarios.Stop(1000);
        Assert.True(r.AliveBefore);
        Assert.False(r.AliveAfter);
    }

    [Theory(DisplayName = "décalage de pose : un saut de 0,5 m vaut 0,5·e^−1 m 100 ms plus tard ; au-delà de 2 m, pas de décalage")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void PoseShiftDecays(int hz)
    {
        var (jump, largeSmoothed) = RollbackLissageScenarios.PoseDecay(hz);
        output.WriteLine($"{hz} Hz : attendu {jump.Expected:F5} m, mesuré {jump.Measured:F5} m");
        Assert.InRange(jump.Measured, jump.Expected * .995f, jump.Expected * 1.005f);
        Assert.False(largeSmoothed);
    }

    [Theory(DisplayName = "rampe du couple : |ΔT_pub − ΔT_phys| ≤ 1,2 N·m sur toute fenêtre de 10 ms, couple publié continu à la bascule")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void TorqueRampIsBounded(int hz)
    {
        RollbackLissageScenarios.TorqueResult r = RollbackLissageScenarios.Torque(hz, 200);
        output.WriteLine($"{hz} Hz, D = {r.Depth} : bascule au pas {r.SwitchStep}, fenêtre max {r.MaxWindowNm:F3} N·m (limite {r.LimitNm:F2}), saut publié {r.SwitchStepJumpNm:F3} N·m, "
            + $"saut physique {r.PhysicalJumpNm:F3} N·m, décalage de pose {r.PoseShiftMeters:F4} m puis {r.PoseShiftAfter100msMeters:F4} m 100 ms plus tard");
        Assert.NotEqual(0, r.SwitchStep);
        Assert.True(r.MaxWindowNm <= r.LimitNm + 1e-3f, $"fenêtre de 10 ms à {r.MaxWindowNm} N·m (limite {r.LimitNm})");
        Assert.True(r.SwitchStepJumpNm <= r.LimitNm, $"saut du couple publié à la bascule : {r.SwitchStepJumpNm} N·m");
    }

    [Theory(DisplayName = "replay format 8 : la course avec rollback, écrite puis relue, se rejoue avec le même solveur à chaque pas")]
    [InlineData(1000)]
    [InlineData(2000)]
    public void ReplayWithRollbacksIsIdentical(int hz)
    {
        RollbackLissageScenarios.ReplayResult r = RollbackLissageScenarios.Replay(hz, 200);
        output.WriteLine($"{hz} Hz, D = {r.Depth} : bascule au pas {r.SwitchStep}, {r.Steps} pas, corrections enregistrées {r.Corrections} lues {r.CorrectionsRead}, "
            + $"fichier {r.FileBytes} octets, format {r.FormatVersion}, premier écart {r.FirstMismatchStep}");
        Assert.Equal(9, r.FormatVersion);
        Assert.Equal(1, r.Corrections);
        Assert.Equal(1, r.CorrectionsRead);
        Assert.Equal(-1, r.FirstMismatchStep);
    }
}
