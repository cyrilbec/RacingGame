using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/ControlsCockpitChecks.cs (plan 127) : Contrôles de cockpit.</summary>
[Collection("Allocations")]
public sealed class ControlsCockpitAllocationsTests
{
    [Fact(DisplayName = "temps réel : zéro allocation sur le thread de simulation (session complète)")]
    public void RealtimeAllocationScenarios_SimulationThread()
    {
        RealtimeAllocationScenarios.SimulationThread();
    }
}
