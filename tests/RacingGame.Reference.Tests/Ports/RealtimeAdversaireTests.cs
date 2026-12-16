using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot A portés de Registres/RealtimeAdversaireChecks.cs (plan 127).</summary>
public sealed class RealtimeAdversaireTests
{
    [Fact(DisplayName = "trafic : contenu (joueur puis adversaires), nouvel essai et file pleine comptée")]
    public void WildlifeTrafficScenarios_ContentAndRetry()
    {
        WildlifeTrafficScenarios.ContentAndRetry(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
