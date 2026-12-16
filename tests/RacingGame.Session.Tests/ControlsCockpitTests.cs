using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Session.Tests;

/// <summary>Contrôles à mesure d'allocation de Registres/ControlsCockpitChecks.cs (plan 126), jamais en parallèle.</summary>
[Collection("Allocations")]
public sealed class ControlsCockpitAllocationsTests
{
    private static readonly string Stages = Path.Combine(TestPaths.Content, "stages");

    [Fact(DisplayName = "temps réel : zéro allocation du support de caméra capot (session sans puis avec ConfigureHoodMount)")]
    public void RealtimeAllocationScenarios_HoodMountSession()
    {
        RealtimeAllocationScenarios.HoodMountSession(TestVehicles.Specs(TestVehicles.ReferenceId));
    }
}
