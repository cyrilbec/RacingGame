using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Sites porte:Reference de lot B portés de Registres/SlopeSkyChecks.cs (plan 127) : Hôte.</summary>
[Collection("Allocations")]
public sealed class SlopeSkyAllocationsTests
{
    [Fact(DisplayName = "host : gamehost (Create, Start, 120 Tick, zéro allocation, Dispose sans thread, empreinte au bit contre SessionComposer)")]
    public void GameHostScenarios_Verify()
    {
        GameHostScenarios.Verify();
    }
}
