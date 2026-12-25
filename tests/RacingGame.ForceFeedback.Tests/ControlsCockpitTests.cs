using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>Contrôles portés de Registres/ControlsCockpitChecks.cs (plan 126).</summary>
public sealed class ControlsCockpitTests
{
    [Fact(DisplayName = "traitement, rejeu et cycle de vie du retour de force")]
    public void FfbProcessingScenarios_Verify()
    {
        FfbProcessingScenarios.Verify();
    }

    [Fact(DisplayName = "FFB : l'amortissement de butée agit au-delà du braquage maximal")]
    public void FfbRackStopScenarios_DampingActsBeyondTheLock()
    {
        FfbRackStopScenarios.DampingActsBeyondTheLock();
    }

    [Fact(DisplayName = "FFB : la butée ne tire jamais vers la butée et monte avec la pénétration")]
    public void FfbRackStopScenarios_NeverPullsIntoTheStopAndBuildsUp()
    {
        FfbRackStopScenarios.NeverPullsIntoTheStopAndBuildsUp();
    }

    [Fact(DisplayName = "FFB : volant lâché contre la butée, sans gain de vitesse")]
    public void FfbRackStopScenarios_ReleasedWheelDoesNotGainSpeed()
    {
        FfbRackStopScenarios.ReleasedWheelDoesNotGainSpeed();
    }

    [Fact(DisplayName = "FFB : un échantillon moyenné garde l'angle physique du volant")]
    public void FfbRackStopScenarios_MeanKeepsThePhysicalAngle()
    {
        FfbRackStopScenarios.MeanKeepsThePhysicalAngle();
    }

    [Fact(DisplayName = "FFB : la butée revient avec la rampe de reprise")]
    public void FfbRackStopScenarios_RampsBackAfterAnInterruption()
    {
        FfbRackStopScenarios.RampsBackAfterAnInterruption();
    }

    [Fact(DisplayName = "FFB : la vitesse du volant suit ses lectures à toute cadence de sortie")]
    public void FfbRackStopScenarios_WheelSpeedFollowsTheReadings()
    {
        FfbRackStopScenarios.WheelSpeedFollowsTheReadings();
    }

    [Fact(DisplayName = "FFB : processeur remplaçable (catalogue, repli, équivalence au bit)")]
    public void FfbProcessorCatalogScenarios_Verify()
    {
        FfbProcessorCatalogScenarios.Verify();
    }
}
