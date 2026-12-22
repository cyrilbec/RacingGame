using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Sons de conduite synthétisés et canal tactile (chantier ressenti, sorties).</summary>
public sealed class SonsConduiteTests
{
    [Fact(DisplayName = "sons de conduite : vibreur, turbo, frein moteur, buffeting et niveaux tactiles")]
    public void DrivingSoundScenarios_Verify()
    {
        DrivingSoundScenarios.Verify();
    }
}
