using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Contrôles portés de Registres/TracksideChecks.cs (plan 126).</summary>
public sealed class TracksideTests
{
    [Fact(DisplayName = "bord de piste : ReglageAbsentActif")]
    public void BordDePisteScenarios_ReglageAbsentActif()
    {
        BordDePisteScenarios.ReglageAbsentActif();
    }
}
