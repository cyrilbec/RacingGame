using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/ImpactAudioChecks.cs (plan 127).</summary>
[Collection("Allocations")]
public sealed class ImpactAudioAllocationsTests
{
    [Fact(DisplayName = "chocs de carrosserie : fenêtre, réfractaire, frottement, zones, 400 et 1000 Hz, allocations")]
    public void ChassisImpactScenarios_Verify()
    {
        ChassisImpactScenarios.Verify();
    }

    [Fact(DisplayName = "chocs de roue : butée, retombée, vibreur, réfractaire, 400 et 1000 Hz, allocations")]
    public void WheelImpactScenarios_Verify()
    {
        WheelImpactScenarios.Verify();
    }
}
