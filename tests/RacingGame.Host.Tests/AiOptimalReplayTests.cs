using Xunit;

namespace RacingGame.Host.Tests;

/// <summary>Contrôles portés de Registres/AiOptimalReplayChecks.cs (plan 126).</summary>
public sealed class AiOptimalReplayTests
{
    [Fact(DisplayName = "Replay : aller-retour d’écriture et de lecture, toutes les commandes au bit près")]
    public void ReplayScenarios_RoundTrip()
    {
        ReplayScenarios.RoundTrip();
    }
}
