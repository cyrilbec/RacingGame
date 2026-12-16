using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>Contrôles portés de Registres/RealtimeAdversaireChecks.cs (plan 126).</summary>
public sealed class RealtimeAdversaireTests
{
    [Fact(DisplayName = "Fréquence FFB : décimation à 360 Hz depuis 400 et 2 000 Hz (lots, moyenne, composante à 19 Hz)")]
    public void FfbRateScenarios_Decimation()
    {
        FfbRateScenarios.Decimation();
    }

    [Fact(DisplayName = "Fréquence FFB : débordement de la file, 36 lots sautés puis reprise")]
    public void FfbRateScenarios_Overflow()
    {
        FfbRateScenarios.Overflow();
    }

    [Fact(DisplayName = "Fréquence FFB : un lot par lecture, télémétrie identique au bit près")]
    public void FfbRateScenarios_SingleBatchMatchesLatest()
    {
        FfbRateScenarios.SingleBatchMatchesLatest();
    }
}
