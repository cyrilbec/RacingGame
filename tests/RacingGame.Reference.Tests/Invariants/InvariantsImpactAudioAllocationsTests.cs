using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>Invariants portés de Registres/ImpactAudioChecks.cs qui lisent les allocations du fil (plan 127).</summary>
[Collection("Allocations")]
public sealed class InvariantsImpactAudioAllocationsTests
{
    [Fact(DisplayName = "parc : compliance des silentblocs : pincement établi 0,014 rad, 63,2 % à 20 ms, saturation à 0,05 rad")]
    public void ParcAnalytique_K4()
    {
        ParcCouverture.Reference(ParcAnalytique.K4, () => ParcCompliance.K4(TestPaths.Vehicles));
    }
}
