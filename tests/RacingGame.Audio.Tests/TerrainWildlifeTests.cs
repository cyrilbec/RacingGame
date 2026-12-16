using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Audio.Tests;

/// <summary>Contrôles portés de Registres/TerrainWildlifeChecks.cs (plan 126).</summary>
public sealed class TerrainWildlifeTests
{
    [Fact(DisplayName = "drainage : format RWB1, cuvette synthétique, pentes et repli")]
    public void DrainageScenarios_Verify()
    {
        DrainageScenarios.Verify();
    }
}
