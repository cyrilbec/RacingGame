using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Contrôles portés de Registres/ImpactAudioChecks.cs (plan 126).</summary>
public sealed class ImpactAudioTests
{
    [Fact(DisplayName = "physique : H6 OptimalTrajectory sans ModelSignature : ignorée avec AVERT")]
    public void PhysiqueModeleScenarios_H6()
    {
        PhysiqueModeleScenarios.H6();
    }
}
