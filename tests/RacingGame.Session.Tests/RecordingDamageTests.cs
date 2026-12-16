using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/RecordingDamageChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class RecordingDamageAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "enregistrement : zéro allocation par pas")]
    public void RecordingScenarios_ZeroAllocationPerStep()
    {
        RecordingScenarios.ZeroAllocationPerStep();
    }

    [Fact(DisplayName = "enregistrement : réserve vide")]
    public void RecordingScenarios_EmptyReserve()
    {
        RecordingScenarios.EmptyReserve();
    }
}
