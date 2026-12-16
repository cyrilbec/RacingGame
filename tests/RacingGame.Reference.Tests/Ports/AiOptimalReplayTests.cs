using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/AiOptimalReplayChecks.cs (plan 127) : Contrôles de rejeu.</summary>
public sealed class AiOptimalReplayTests
{
    [Fact(DisplayName = "Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Porsche 992)")]
    public void ReplayScenarios_RecorderIsTransparent_Porsche()
    {
        ReplayScenarios.RecorderIsTransparent(TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Porsche 992)")]
    public void ReplayScenarios_DeterministicLap_Porsche()
    {
        ReplayScenarios.DeterministicLap(TestVehicles.ReferenceId, TestVehicles.Specs(TestVehicles.ReferenceId));
    }

    [Fact(DisplayName = "Replay : le décorateur d’enregistrement est transparent, la source rejoue pas à pas (Mercedes-AMG GT3)")]
    public void ReplayScenarios_RecorderIsTransparent_Mercedes()
    {
        ReplayScenarios.RecorderIsTransparent(TestVehicles.SecondId, TestVehicles.Specs(TestVehicles.SecondId));
    }

    [Fact(DisplayName = "Replay : un tour de l’ovale piloté par l’IA, écrit, relu et re-simulé à l’identique (Mercedes-AMG GT3)")]
    public void ReplayScenarios_DeterministicLap_Mercedes()
    {
        ReplayScenarios.DeterministicLap(TestVehicles.SecondId, TestVehicles.Specs(TestVehicles.SecondId));
    }
}
