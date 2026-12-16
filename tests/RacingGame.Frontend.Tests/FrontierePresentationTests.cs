using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Contrôles portés de Registres/FrontierePresentationChecks.cs (plan 126).</summary>
public sealed class FrontierePresentationTests
{
    [Fact(DisplayName = "végétation : aucune couronne ne traverse un mur (long_beach)")]
    public void VegetationMursScenarios_Verify()
    {
        VegetationMursScenarios.Verify("long_beach");
    }
}
