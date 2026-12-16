using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.EndToEnd.Tests;

/// <summary>Sites porte:EndToEnd portés de Registres/SlopeSkyChecks.cs (plan 127).</summary>
[Collection("Processus")]
public sealed class SlopeSkyTests
{
    [Fact(DisplayName = "mode photo : optique et état")]
    public void PhotoModeScenarios_Verify()
    {
        PhotoModeScenarios.Verify();
    }

    [Fact(DisplayName = "garde-fous : builds négatifs de G1 à G7 et témoins conformes")]
    public void GardeFousScenarios_Verify()
    {
        GardeFousScenarios.Verify();
    }
}
