using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>Contrôles portés de Registres/ControlsCockpitChecks.cs (plan 126).</summary>
public sealed class ControlsCockpitTests
{
    [Fact(DisplayName = "traitement, rejeu et cycle de vie du retour de force")]
    public void FfbProcessingScenarios_Verify()
    {
        FfbProcessingScenarios.Verify();
    }

    [Fact(DisplayName = "FFB : processeur remplaçable (catalogue, repli, équivalence au bit)")]
    public void FfbProcessorCatalogScenarios_Verify()
    {
        FfbProcessorCatalogScenarios.Verify();
    }
}
