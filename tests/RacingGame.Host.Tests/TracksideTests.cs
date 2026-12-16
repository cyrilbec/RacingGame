using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/TracksideChecks.cs (plan 126).</summary>
public sealed class TracksideTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "bord de piste : DebrisCasse")]
    public void BordDePisteScenarios_DebrisCasse()
    {
        BordDePisteScenarios.DebrisCasse(Path.Combine(Stages, "sebring"));
    }
}
