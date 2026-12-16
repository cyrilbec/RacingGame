using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles portés de Registres/RubberSurfaceChecks.cs (plan 126).</summary>
public sealed class RubberSurfaceTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "gomme : dépôt et rejeu")]
    public void RubberDepositScenarios_Verify()
    {
        RubberDepositScenarios.Verify();
    }
}
